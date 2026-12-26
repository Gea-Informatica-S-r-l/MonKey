using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Threading;

namespace MonKey.Spike.Update;

internal enum UpdateState { None, Checking, UpToDate, Available, Downloading, Verifying, Failed }

/// <summary>
/// Aggiornamenti da GitHub Releases: legge l'ultima release pubblicata (non le bozze né le pre-release), e se la sua
/// versione è più nuova scarica il setup allegato, ne controlla l'impronta SHA-256 (quella che GitHub calcola per
/// ogni file allegato) e lo avvia (<see cref="IInstallation.StartSetup"/>). Niente parte senza un tocco dell'utente;
/// il controllo automatico (all'avvio e ogni 24 ore) si può spegnere.
/// </summary>
/// <remarks>
/// Tutto gira sul thread dell'interfaccia (le attese di rete non lo bloccano); <see cref="Changed"/> arriva lì.
/// Un setup senza impronta pubblicata non si installa. Quando ci sarà il certificato, va controllata anche la firma.
/// </remarks>
internal sealed class UpdateChecker
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/Gea-Informatica-S-r-l/MonKey/releases/latest";
    // Primo controllo un po' dopo l'avvio (non deve rallentarlo), poi una volta al giorno.
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    private static readonly HttpClient Http = CreateClient();

    private readonly IInstallation installation;
    private readonly DispatcherTimer timer = new();
    private Func<bool> automaticChecks = () => false;
    private string? setupUrl;
    private string? setupSha256;
    private long setupSize;
    private int lastPercent = -1;

    public UpdateChecker(IInstallation installation)
    {
        this.installation = installation;
        CurrentVersion = Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0));
        timer.Tick += (_, _) =>
        {
            timer.Interval = CheckInterval;
            if (automaticChecks() && State is UpdateState.None or UpdateState.UpToDate or UpdateState.Failed)
                _ = CheckAsync();
        };
    }

    /// <summary>Dopo ogni cambio di stato o di avanzamento.</summary>
    public event Action? Changed;

    /// <summary>Il setup è partito: MonKey deve chiudersi, il setup lo riapre aggiornato.</summary>
    public event Action? SetupStarted;

    public Version CurrentVersion { get; }

    /// <summary>Controllo automatico scelto nel setup (vale finché l'utente non sceglie nelle opzioni).</summary>
    public bool CheckByDefault => installation.CheckUpdatesByDefault;

    /// <summary>Gli aggiornamenti funzionano solo per MonKey installato dal setup.</summary>
    public bool Enabled => installation.IsInstalled;

    public UpdateState State { get; private set; }

    /// <summary>Versione nuova trovata, da <see cref="UpdateState.Available"/> in poi.</summary>
    public Version? AvailableVersion { get; private set; }

    /// <summary>Avanzamento dello scaricamento, da 0 a 1.</summary>
    public double Progress { get; private set; }

    /// <summary>C'è qualcosa da mostrare all'utente (punto arancione su ⚙).</summary>
    public bool HasNews => State is UpdateState.Available or UpdateState.Downloading or UpdateState.Verifying
        || (State == UpdateState.Failed && AvailableVersion != null);

    /// <summary>Avvia i controlli automatici, se <paramref name="enabled"/> dice di sì al momento del controllo.</summary>
    public void Start(Func<bool> enabled)
    {
        if (!Enabled) return;
        automaticChecks = enabled;
        timer.Interval = FirstCheckDelay;
        timer.Start();
    }

    /// <summary>Cerca adesso una versione nuova.</summary>
    public async Task CheckAsync()
    {
        if (!Enabled || State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Verifying) return;
        SetState(UpdateState.Checking);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await Http.SendAsync(request);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) { SetState(UpdateState.UpToDate); return; }   // nessuna release
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var release = json.RootElement;
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version) || Normalize(version) <= CurrentVersion)
            {
                SetState(UpdateState.UpToDate);
                return;
            }
            version = Normalize(version);
            var name = installation.SetupFileName(version);
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name) continue;
                var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
                if (digest == null || !digest.StartsWith("sha256:", StringComparison.Ordinal)) break;   // senza impronta non si installa
                setupUrl = asset.GetProperty("browser_download_url").GetString();
                setupSha256 = digest["sha256:".Length..].ToLowerInvariant();
                setupSize = asset.GetProperty("size").GetInt64();
                AvailableVersion = version;
                SetState(UpdateState.Available);
                return;
            }
            SetState(UpdateState.UpToDate);   // release senza setup per Windows (o senza impronta): niente da fare
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"MonKey: controllo aggiornamenti non riuscito: {e.Message}");
            SetState(UpdateState.Failed);
        }
    }

    /// <summary>Scarica il setup della versione nuova, ne controlla l'impronta e lo avvia.</summary>
    public async Task InstallAsync()
    {
        if (AvailableVersion == null || setupUrl == null || setupSha256 == null
            || State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Verifying) return;
        var folder = Path.Combine(Path.GetTempPath(), "MonKey", "updates");
        var file = Path.Combine(folder, installation.SetupFileName(AvailableVersion));
        Progress = 0;
        lastPercent = -1;
        SetState(UpdateState.Downloading);
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);   // scaricamenti vecchi o a metà
            Directory.CreateDirectory(folder);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var response = await Http.GetAsync(setupUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync();
                await using var output = File.Create(file);
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    hash.AppendData(buffer, 0, read);
                    done += read;
                    ReportProgress(setupSize > 0 ? (double)done / setupSize : 0);
                }
                if (done != setupSize) throw new IOException($"scaricati {done} byte invece di {setupSize}");
            }

            SetState(UpdateState.Verifying);
            if (Convert.ToHexStringLower(hash.GetHashAndReset()) != setupSha256)
                throw new IOException("l'impronta del setup scaricato non è quella pubblicata");

            if (installation.StartSetup(file)) SetupStarted?.Invoke();
            else SetState(UpdateState.Available);   // permesso negato: si può riprovare
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            System.Diagnostics.Debug.WriteLine($"MonKey: aggiornamento non riuscito: {e.Message}");
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            SetState(UpdateState.Failed);
        }
    }

    private void ReportProgress(double progress)
    {
        Progress = Math.Clamp(progress, 0, 1);
        int percent = (int)(Progress * 100);
        if (percent == lastPercent) return;   // un ridisegno per punto percentuale
        lastPercent = percent;
        Changed?.Invoke();
    }

    private void SetState(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        // GitHub vuole un User-Agent: un nome generico, nessun dato dell'utente.
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MonKey-Updater", "1"));
        return client;
    }
}
