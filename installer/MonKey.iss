; Setup di MonKey per Windows (Inno Setup 6.7).
; Aggiornamenti: MonKey (Update\UpdateChecker.cs) scarica il setup di una release e lo avvia con
;   /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /restart=1
; usando le scelte dell'installazione precedente; con /restart=1 alla fine riapre MonKey.
; Non si compila a mano: lo fa installer\Build-Setup.ps1, che pubblica l'app e passa
;   /DAppVersion=0.1.0  /DPublishDir=...\publish\win-x64  [/DSign /Smonkey=...]
; Con /DSign il setup e il programma di disinstallazione vengono firmati con il comando "monkey" (signtool).

#ifndef AppVersion
  #error Manca /DAppVersion: usa installer\Build-Setup.ps1
#endif
#ifndef PublishDir
  #error Manca /DPublishDir: usa installer\Build-Setup.ps1
#endif
#ifndef VCRedist
  #error Manca /DVCRedist: usa installer\Build-Setup.ps1
#endif

#define AppName "MonKey"
#define AppExe "MonKey.exe"
#define Publisher "Gea Informatica S.r.l."
#define RepoUrl "https://github.com/Gea-Informatica-S-r-l/MonKey"

; Voci scaricate a richiesta: stessi file, indirizzi e impronte di tools\Get-PiperVoices.ps1 (da tenere allineati).
#define RiccardoUrl "https://huggingface.co/rhasspy/piper-voices/resolve/main/it/it_IT/riccardo/x_low"
#define RiccardoOnnx "it_IT-riccardo-x_low.onnx"
#define RiccardoOnnxSha "1368de15f123275a7ef951c9e5e30be0f58a032daa14a0da44037443c1d1d21b"
#define RiccardoJson "it_IT-riccardo-x_low.onnx.json"
#define RiccardoJsonSha "146ab9c634afe524e9fb7530f2510df7a42fb1db56b52658ca1fb3d98001a62a"
#define RiccardoSize 28134952
#define EnglishVoicesUrl "https://huggingface.co/rhasspy/piper-voices/resolve/6992629d6fdfcf57cbf19cae34e747a532a390f6/en"
#define CoriUrl EnglishVoicesUrl + "/en_GB/cori/high"
#define CoriOnnx "en_GB-cori-high.onnx"
#define CoriOnnxSha "470b4dd634c98f8a4850d7626ffc3dfc90774628eeef6605a6dd8f88f30a5903"
#define CoriJson "en_GB-cori-high.onnx.json"
#define CoriJsonSha "9e7fb5b5671612c22f3c81cbe46c1ae87b031a4632bcb509e499dad6f1e2adec"
#define CoriSize 114224315
#define JoeUrl EnglishVoicesUrl + "/en_US/joe/medium"
#define JoeOnnx "en_US-joe-medium.onnx"
#define JoeOnnxSha "abf4b998e34045cbd00eaf050de2de620f81ded6eb8b85a24b022a1c2b3f08d2"
#define JoeJson "en_US-joe-medium.onnx.json"
#define JoeJsonSha "9b91a652090ffa8a49e36569afa9acc8ead2b3a22a950e8e6ca11914f3e85d56"
#define JoeSize 63228268

; Licenza: in italiano la traduzione non ufficiale (con l'avviso richiesto dalla FSF) seguita dal testo inglese,
; che è l'unico valido; se il file non c'è, il testo inglese.
#if FileExists(AddBackslash(SourcePath) + "License.it.txt")
  #define LicenseIt "License.it.txt"
#else
  #define LicenseIt "..\LICENSE"
#endif

[Setup]
; AppId identifica MonKey per aggiornamenti e disinstallazione: non va mai cambiato.
AppId={{1BB579E9-EFE4-4397-AAE1-96D7D4270CBC}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppCopyright=© {#Publisher}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Publisher}
VersionInfoDescription={#AppName} Setup
; In Program Files per tutti gli utenti: è anche il requisito di uiAccess. Niente pagina per cambiare cartella.
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
WizardImageFile=WizardImage.png
WizardSmallImageFile=WizardSmallImage.png
SetupIconFile=..\src\MonKey.Spike\MonKey.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
; Se MonKey è aperto, il setup lo chiude prima di sostituire i file.
CloseApplications=yes
RestartApplications=no
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\publish\setup
OutputBaseFilename=MonKey-Setup-{#AppVersion}
#ifdef Sign
SignTool=monkey
SignedUninstaller=yes
#endif

; La lingua scelta all'inizio (proposta quella di Windows) è anche la lingua dell'interfaccia di MonKey
; (HKLM\Software\MonKey\Language). Aggiornando si riusa quella dell'installazione precedente.
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=yes

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"; LicenseFile: "{#LicenseIt}"
Name: "en"; MessagesFile: "compiler:Default.isl"; LicenseFile: "..\LICENSE"

[Messages]
it.WelcomeLabel2=Questa procedura installa [name/ver] sul computer.%n%nMonKey è una tastiera a tasti grandi per lo schermo touch.%n%nChiudi le altre applicazioni prima di continuare.
it.WizardSelectComponents=Voci
it.SelectComponentsDesc=Scegli le voci per far parlare MonKey.
it.SelectComponentsLabel2=Serena è sempre inclusa. Le altre voci si scaricano da internet durante l'installazione.%nLe voci di Windows funzionano sempre, anche senza queste.
it.WizardSelectTasks=Opzioni
it.SelectTasksDesc=Cosa deve fare l'installazione?
it.SelectTasksLabel2=Scegli le opzioni, poi fai clic su Avanti.
it.FinishedLabel=MonKey è installato.%n%nAl primo avvio MonKey ti aiuta a scegliere lo schermo della tastiera e a provare la voce.
en.WelcomeLabel2=This will install [name/ver] on your computer.%n%nMonKey is a keyboard with large keys for the touch screen.%n%nClose other applications before continuing.
en.WizardSelectComponents=Voices
en.SelectComponentsDesc=Choose the voices MonKey speaks with.
en.SelectComponentsLabel2=Serena (Italian) is always included. The other voices are downloaded from the internet during installation.%nWindows voices always work, even without these.
en.WizardSelectTasks=Options
en.SelectTasksDesc=What should Setup do?
en.SelectTasksLabel2=Choose the options, then click Next.
en.FinishedLabel=MonKey is installed.%n%nOn first start MonKey helps you choose the keyboard screen and try the voice.

[CustomMessages]
it.TypeCustom=Personalizzata
it.VoiceSerena=Serena, voce italiana femminile (inclusa)
it.VoiceRiccardo=Riccardo, voce italiana maschile (da scaricare, 28 MB)
it.VoiceCori=Cori, voce inglese femminile (da scaricare, 114 MB)
it.VoiceJoe=Joe, voce inglese maschile (da scaricare, 63 MB)
it.TaskDesktop=Crea un'icona sul desktop
it.TaskAutostart=Avvia MonKey all'accesso a Windows
it.TaskUpdates=Controlla su internet se ci sono aggiornamenti (si può cambiare dalle opzioni)
it.RunNow=Avvia MonKey adesso
it.InstallingVCRedist=Installazione del runtime Visual C++ di Microsoft (serve alla voce)...
it.DownloadTitle=Scaricamento delle voci
it.DownloadDesc=Ogni file scaricato viene controllato prima di installarlo.
it.DownloadFailed=Non è stato possibile scaricare la voce %1 (%2).%n%nMonKey si installa lo stesso, con le altre voci e le voci di Windows.
it.UninstallData=Eliminare anche le frasi pronte, le parole imparate e le opzioni di MonKey?%n%nSe pensi di reinstallare MonKey, rispondi No.
en.TypeCustom=Custom
en.VoiceSerena=Serena, Italian female voice (included)
en.VoiceRiccardo=Riccardo, Italian male voice (download, 28 MB)
en.VoiceCori=Cori, English female voice (download, 114 MB)
en.VoiceJoe=Joe, English male voice (download, 63 MB)
en.TaskDesktop=Create a desktop icon
en.TaskAutostart=Start MonKey when signing in to Windows
en.TaskUpdates=Check the internet for updates (can be changed in the options)
en.RunNow=Start MonKey now
en.InstallingVCRedist=Installing the Microsoft Visual C++ runtime (needed by the voice)...
en.DownloadTitle=Downloading voices
en.DownloadDesc=Each downloaded file is checked before it is installed.
en.DownloadFailed=The voice %1 could not be downloaded (%2).%n%nMonKey is installed anyway, with the other voices and the Windows voices.
en.UninstallData=Also delete MonKey's ready phrases, learned words and options?%n%nIf you plan to reinstall MonKey, answer No.

[Types]
; Un solo tipo: la pagina delle voci mostra solo le caselle, senza l'elenco dei tipi di installazione.
Name: "custom"; Description: "{cm:TypeCustom}"; Flags: iscustom

[Components]
; Cori si spunta da sola nel setup inglese, alla prima installazione (vedi CurPageChanged).
Name: "serena"; Description: "{cm:VoiceSerena}"; Types: custom; Flags: fixed
Name: "riccardo"; Description: "{cm:VoiceRiccardo}"; ExtraDiskSpaceRequired: {#RiccardoSize}
Name: "cori"; Description: "{cm:VoiceCori}"; ExtraDiskSpaceRequired: {#CoriSize}
Name: "joe"; Description: "{cm:VoiceJoe}"; ExtraDiskSpaceRequired: {#JoeSize}

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktop}"
Name: "autostart"; Description: "{cm:TaskAutostart}"; Flags: unchecked
Name: "updates"; Description: "{cm:TaskUpdates}"

[Files]
; Tutta la cartella pubblicata (self-contained: .NET, Avalonia, ONNX Runtime, espeak-ng, dizionari, licenze, Serena).
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Voci scaricate in {tmp} dalla pagina di download (vedi DownloadVoice); se il download non è riuscito si saltano.
Source: "{tmp}\{#RiccardoOnnx}"; DestDir: "{app}\Voices"; Components: riccardo; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#RiccardoJson}"; DestDir: "{app}\Voices"; Components: riccardo; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#CoriOnnx}"; DestDir: "{app}\Voices"; Components: cori; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#CoriJson}"; DestDir: "{app}\Voices"; Components: cori; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#JoeOnnx}"; DestDir: "{app}\Voices"; Components: joe; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#JoeJson}"; DestDir: "{app}\Voices"; Components: joe; Flags: external ignoreversion skipifsourcedoesntexist
; Runtime Visual C++ (per ONNX Runtime, cioè la voce Piper): solo se manca o è più vecchio della 14.40 (vedi VCRedistNeeded).
Source: "{#VCRedist}"; DestDir: "{tmp}"; DestName: "vc_redist.x64.exe"; Flags: deleteafterinstall; Check: VCRedistNeeded

[InstallDelete]
; Fino alla 0.1.0 l'eseguibile si chiamava MonKey.Spike.exe: aggiornando, i file col nome vecchio si tolgono.
Type: files; Name: "{app}\MonKey.Spike.exe"
Type: files; Name: "{app}\MonKey.Spike.dll"
Type: files; Name: "{app}\MonKey.Spike.deps.json"
Type: files; Name: "{app}\MonKey.Spike.runtimeconfig.json"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Avvio all'accesso, per tutti gli utenti del computer (si può spegnere da Gestione attività > App di avvio).
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; \
  ValueData: """{app}\{#AppExe}"""; Tasks: autostart; Flags: uninsdeletevalue
; Senza l'opzione, un avvio automatico lasciato da un'installazione precedente si toglie.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "{#AppName}"; \
  Flags: deletevalue; Tasks: not autostart

; Controllo degli aggiornamenti scelto qui: MonKey lo usa finché l'utente non sceglie nelle opzioni.
Root: HKLM; Subkey: "Software\MonKey"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\MonKey"; ValueType: dword; ValueName: "CheckUpdates"; ValueData: 1; Tasks: updates
Root: HKLM; Subkey: "Software\MonKey"; ValueType: dword; ValueName: "CheckUpdates"; ValueData: 0; Tasks: not updates
; Lingua dell'interfaccia: quella del setup ("it", "en"), finché l'utente non ne sceglie un'altra nelle opzioni.
Root: HKLM; Subkey: "Software\MonKey"; ValueType: string; ValueName: "Language"; ValueData: "{language}"

[Run]
; Prima di tutto il runtime Visual C++, in silenzio e senza riavvio (il setup è già amministratore).
Filename: "{tmp}\vc_redist.x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "{cm:InstallingVCRedist}"; \
  Flags: waituntilterminated; Check: VCRedistNeeded
; Parte come l'utente che ha avviato il setup, non come amministratore.
Filename: "{app}\{#AppExe}"; Description: "{cm:RunNow}"; Flags: postinstall nowait skipifsilent runasoriginaluser
; Aggiornamento avviato da MonKey (/restart=1): lo riapre, sempre come l'utente che lo stava usando.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: RestartRequested

[Code]
var
  DownloadPage: TDownloadWizardPage;
  ComponentsShown: Boolean;

function RestartRequested: Boolean;
begin
  Result := ExpandConstant('{param:restart|0}') = '1';
end;

// ONNX Runtime vuole il runtime Visual C++ 2015-2022 x64 almeno 14.40: con uno più vecchio può bloccarsi.
// Risultato fissato alla prima chiamata, così [Files] e [Run] decidono allo stesso modo.
var
  VCRedistChecked, VCRedistMissing: Boolean;

function VCRedistNeeded: Boolean;
var
  Key: String;
  Installed, Major, Minor: Cardinal;
begin
  if not VCRedistChecked then begin
    Key := 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
    VCRedistMissing := not (RegQueryDWordValue(HKLM64, Key, 'Installed', Installed) and (Installed = 1) and
      RegQueryDWordValue(HKLM64, Key, 'Major', Major) and RegQueryDWordValue(HKLM64, Key, 'Minor', Minor) and
      ((Major > 14) or ((Major = 14) and (Minor >= 40))));
    VCRedistChecked := True;
  end;
  Result := VCRedistMissing;
end;

// Voce già installata e intatta (aggiornamento): non serve scaricarla di nuovo.
function VoiceInstalled(const Onnx, OnnxSha, Json, JsonSha: String): Boolean;
var
  OnnxPath, JsonPath: String;
begin
  OnnxPath := ExpandConstant('{app}\Voices\') + Onnx;
  JsonPath := ExpandConstant('{app}\Voices\') + Json;
  Result := FileExists(OnnxPath) and FileExists(JsonPath) and
    (CompareText(GetSHA256OfFile(OnnxPath), OnnxSha) = 0) and (CompareText(GetSHA256OfFile(JsonPath), JsonSha) = 0);
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(CustomMessage('DownloadTitle'), CustomMessage('DownloadDesc'), nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

// Prima installazione in inglese: Cori spuntata, così MonKey parla subito nella lingua scelta.
// Aggiornando restano le scelte dell'installazione precedente.
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectComponents) and not ComponentsShown then begin
    ComponentsShown := True;
    if (ActiveLanguage = 'en') and not RegValueExists(HKLM, 'Software\MonKey', 'Language') then
      WizardSelectComponents('cori');
  end;
end;

// Scarica una voce scelta; se non riesce (niente internet, file diverso) lo dice e l'installazione continua
// senza quella voce.
procedure DownloadVoice(const Component, Name, Url, Onnx, OnnxSha, Json, JsonSha: String);
begin
  if not WizardIsComponentSelected(Component) or VoiceInstalled(Onnx, OnnxSha, Json, JsonSha) then
    Exit;
  DownloadPage.Clear;
  DownloadPage.Add(Url + '/' + Onnx, Onnx, OnnxSha);
  DownloadPage.Add(Url + '/' + Json, Json, JsonSha);
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
    except
      // Una voce a metà non serve: si tolgono entrambi i file.
      DeleteFile(ExpandConstant('{tmp}\') + Onnx);
      DeleteFile(ExpandConstant('{tmp}\') + Json);
      if DownloadPage.AbortedByUser then
        Log('Download di ' + Name + ' annullato.')
      else
        SuppressibleMsgBox(FmtMessage(CustomMessage('DownloadFailed'), [Name, GetExceptionMessage]),
          mbInformation, MB_OK, IDOK);
    end;
  finally
    DownloadPage.Hide;
  end;
end;

// Scarica le voci scelte prima dell'installazione.
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpReady then begin
    DownloadVoice('riccardo', 'Riccardo', '{#RiccardoUrl}', '{#RiccardoOnnx}', '{#RiccardoOnnxSha}', '{#RiccardoJson}', '{#RiccardoJsonSha}');
    DownloadVoice('cori', 'Cori', '{#CoriUrl}', '{#CoriOnnx}', '{#CoriOnnxSha}', '{#CoriJson}', '{#CoriJsonSha}');
    DownloadVoice('joe', 'Joe', '{#JoeUrl}', '{#JoeOnnx}', '{#JoeOnnxSha}', '{#JoeJson}', '{#JoeJsonSha}');
  end;
end;

// Disinstallazione: le frasi, le parole imparate e le opzioni dell'utente restano, salvo che si scelga di toglierle.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usPostUninstall then begin
    Data := ExpandConstant('{localappdata}\MonKey');
    if DirExists(Data) and
       (SuppressibleMsgBox(CustomMessage('UninstallData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
      DelTree(Data, True, True, True);
  end;
end;
