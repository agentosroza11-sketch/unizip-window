using UniZip.Core.Models;

namespace UniZip.App.Services;

public static class LocalizationService
{
    private static readonly Dictionary<string, (string Km, string En)> Strings = new()
    {
        // Main Window & Title Bar
        ["AppTitle"] = ("UniZip — កម្មវិធីបង្ហាប់ និងអ៊ិនគ្រីបឯកសារ", "UniZip — Archive & Encryptor"),
        ["Add"] = ("បន្ថែម / បង្ហាប់", "Add"),
        ["Extract"] = ("ពន្លា", "Extract"),
        ["Test"] = ("សាកល្បង", "Test"),
        ["Copy"] = ("ចម្លង", "Copy"),
        ["Cut"] = ("កាត់", "Cut"),
        ["Delete"] = ("លុប", "Delete"),
        ["Info"] = ("ព័ត៌មាន", "Info"),
        ["EncryptExe"] = ("អ៊ិនគ្រីប EXE", "Encrypt EXE"),
        ["OpenPassword"] = ("បង្កើតពាក្យសម្ងាត់", "Open Password"),
        ["UzpArchive"] = ("បង្ហាប់ .UZP", "Compress .UZP"),
        ["Settings"] = ("ការកំណត់", "Settings"),
        ["Open"] = ("បើក", "Open"),
        ["Help"] = ("ផ្លូវកាត់ក្តារចុច", "Shortcuts"),
        ["Up"] = ("ឡើងលើ", "Up"),
        ["Computer"] = ("កុំព្យូទ័រ", "Computer"),
        ["Refresh"] = ("ផ្ទុកឡើងវិញ", "Refresh"),
        ["DualPaneToggle"] = ("បិទ/បើកផ្ទាំងពីរ (1×2)", "Toggle Dual Pane (1×2)"),
        ["ClosePane"] = ("បិទផ្ទាំងនេះ", "Close Pane"),
        ["SwitchLanguageA11y"] = ("ប្តូរភាសា (ខ្មែរ / EN)", "Switch Language (Khmer / EN)"),
        ["SearchPlaceholder"] = ("ស្វែងរកឯកសារ...", "Filter files..."),
        ["ColName"] = ("ឈ្មោះ", "Name"),
        ["ColSize"] = ("ទំហំ", "Size"),
        ["ColPacked"] = ("ទំហំបង្ហាប់", "Packed Size"),
        ["ColModified"] = ("កែប្រែចុងក្រោយ", "Modified"),
        ["ColType"] = ("ប្រភេទ", "Type"),
        ["LangToggle"] = ("ខ្មែរ", "EN"),
        ["LangButtonSidebar"] = ("ភាសា៖ ខ្មែរ", "Lang: English"),
        ["ThemeToggle"] = ("ប្តូរពណ៌ផ្ទៃ", "Toggle Theme"),
        ["CloseModal"] = ("បិទ", "Close"),
        ["Apply"] = ("អនុវត្ត", "Apply"),
        ["Cancel"] = ("បោះបង់", "Cancel"),
        ["CompressBtn"] = ("បង្ហាប់", "Compress"),
        ["UnlockBtn"] = ("ដោះសោ", "Unlock"),
        ["BrowseBtn"] = ("ជ្រើសរើស...", "Browse..."),
        ["SelectBtn"] = ("ជ្រើស", "Select"),
        ["HideHintsBar"] = ("លាក់របារផ្លូវកាត់", "Hide Shortcut Hints"),
        ["HintsBarText"] = (
            "Ctrl+N បង្ហាប់  •  Ctrl+E ពន្លា  •  Ctrl+Shift+U អ៊ិនគ្រីប EXE  •  Ctrl+Shift+T ផ្ទាំងថ្មី  •  Ctrl+Shift+D ផ្ទាំងពីរ  •  Ctrl+, ការកំណត់  •  Ctrl+Shift+H លាក់របារ  •  Ctrl+Shift+? ផ្លូវកាត់",
            "Ctrl+N Add  •  Ctrl+E Extract  •  Ctrl+Shift+U Encrypt EXE  •  Ctrl+Shift+T New Tab  •  Ctrl+Shift+D Dual Pane  •  Ctrl+, Settings  •  Ctrl+Shift+H Hide Bar  •  Ctrl+Shift+? Shortcuts"),
        ["HintsBarCompactText"] = (
            "Ctrl+N បង្ហាប់  •  Ctrl+E ពន្លា  •  Ctrl+Shift+U EXE  •  Ctrl+, ការកំណត់",
            "Ctrl+N Add  •  Ctrl+E Extract  •  Ctrl+Shift+U EXE  •  Ctrl+, Settings"),
        ["EngineReady7z"] = ("ប្រព័ន្ធ 7-Zip + SharpCompress + .UZP + EXE រួចរាល់", "7-Zip + SharpCompress + .UZP + EXE Ready"),
        ["EngineReadyManaged"] = ("ប្រព័ន្ធ SharpCompress + .UZP + EXE រួចរាល់", "SharpCompress + .UZP + EXE Ready"),

        // Banners & Ad-hoc Prompts
        ["MsgUseExtract"] = ("សូមប្រើប៊ូតុង 'ពន្លា' ដើម្បីពន្លាឯកសារចេញពីបណ្ណសារនេះ។", "Use Extract to unpack files from this archive."),
        ["MsgSelectArchiveExtract"] = ("សូមជ្រើសរើសឯកសារបង្ហាប់ (.7z, .zip, .rar, .tar, .uzp) ដើម្បីពន្លា។", "Select an archive (.7z, .zip, .rar, .tar, .uzp) to extract."),
        ["MsgSelectArchiveTest"] = ("សូមជ្រើសរើសឯកសារបង្ហាប់ដើម្បីសាកល្បង។", "Select an archive to test."),
        ["MsgSelectFileHash"] = ("សូមជ្រើសរើសឯកសារមួយដើម្បីគណនា CRC-32 / CRC-64 / MD5 / SHA។", "Select a file to compute CRC-32 / CRC-64 / MD5 / SHA-1 / SHA-256."),
        ["MsgFolderNotFound"] = ("រកមិនឃើញថត៖", "Folder not found:"),
        ["MsgOpenArchiveError"] = ("មិនអាចបើកឯកសារបង្ហាប់បានទេ៖", "Failed to open archive:"),
        ["MsgEncryptorError"] = ("កំហុសផ្ទាំងអ៊ិនគ្រីប៖", "Encryptor dialog error:"),
        ["NewFolderTitle"] = ("បង្កើតថតថ្មី", "New Folder"),
        ["NewFolderPlaceholder"] = ("ឈ្មោះថតថ្មី...", "New folder name..."),
        ["RenameTitle"] = ("ប្តូរឈ្មោះ", "Rename"),
        ["PropName"] = ("ឈ្មោះ", "Name"),
        ["PropPath"] = ("ទីតាំង", "Path"),
        ["PropType"] = ("ប្រភេទ", "Type"),
        ["PropSize"] = ("ទំហំ", "Size"),
        ["PropModified"] = ("កែប្រែចុងក្រោយ", "Modified"),
        ["TipAdd"] = ("បន្ថែម / បង្ហាប់ឯកសារ (Ctrl+N)", "Add / Compress (Ctrl+N)"),
        ["TipExtract"] = ("ពន្លាឯកសារបង្ហាប់ (Ctrl+E)", "Extract Archive (Ctrl+E)"),
        ["TipTest"] = ("សាកល្បងឯកសារបង្ហាប់ (Ctrl+T)", "Test Archive (Ctrl+T)"),
        ["TipUzp"] = ("បង្ហាប់ និងអ៊ិនគ្រីបជា .uzp (AES-256-GCM)", "Compress & Encrypt to .uzp (AES-256-GCM)"),
        ["TipEncryptExe"] = ("អ៊ិនគ្រីបឯកសារជា EXE (Ctrl+Shift+U)", "Universal File Encryptor to EXE (Ctrl+Shift+U)"),
        ["TipOpenPw"] = ("បង្កើតពាក្យសម្ងាត់ដោះសោសម្រាប់ Machine ID (Ctrl+Shift+K)", "Generate Open Password for Machine ID (Ctrl+Shift+K)"),

        // Context Menu
        ["CtxOpen"] = ("បើក", "Open"),
        ["CtxAddArchive"] = ("បង្ហាប់ឯកសារ (7z / ZIP / SFX)...", "Add to Archive (7z / ZIP / SFX)..."),
        ["CtxCompressUzp"] = ("បង្ហាប់ និងអ៊ិនគ្រីបជា .UZP...", "Compress & Encrypt to .UZP..."),
        ["CtxEncryptExe"] = ("អ៊ិនគ្រីបជា EXE (ភ្ជាប់ BIOS)...", "Encrypt to EXE (PC BIOS Binding)..."),
        ["CtxExtract"] = ("ពន្លាឯកសារ...", "Extract..."),
        ["CtxExtractSmart"] = ("ពន្លាទីនេះ (Smart)", "Extract Here (Smart)"),
        ["CtxTest"] = ("សាកល្បងឯកសារបង្ហាប់", "Test Archive"),
        ["CtxHash"] = ("ពិនិត្យកូដ Hash (CRC / SHA)...", "Checksum / Hash (CRC / SHA)..."),
        ["CtxSplit"] = ("បំបែក / រួមបញ្ចូលឯកសារ...", "Split / Combine..."),
        ["CtxBenchmark"] = ("វាស់ល្បឿនកុំព្យូទ័រ (Benchmark)", "Benchmark"),
        ["CtxNewFolder"] = ("បង្កើតថតថ្មី (F7)", "New Folder (F7)"),
        ["CtxRename"] = ("ប្តូរឈ្មោះ (F2)", "Rename (F2)"),
        ["CtxProperties"] = ("ព័ត៌មានលម្អិត", "Properties"),
        ["ConfirmDeleteTitle"] = ("លុបធាតុដែលបានជ្រើស?", "Delete selected items?"),
        ["PasswordPlaceholder"] = ("បញ្ចូលពាក្យសម្ងាត់...", "Enter password..."),

        // Settings Dialog
        ["SettingsTitle"] = ("ការកំណត់ UniZip", "UniZip Settings"),
        ["NavAppearance"] = ("រូបរាង", "Appearance"),
        ["NavFonts"] = ("ពុម្ពអក្សរ & ខ្មែរ", "Fonts & Khmer"),
        ["NavArchive"] = ("បង្ហាប់ & 7-Zip", "Archive & 7-Zip"),
        ["NavSecurity"] = ("សុវត្ថិភាព & BIOS", "Security & BIOS"),
        ["NavAbout"] = ("អំពីកម្មវិធី", "About"),
        ["LblLanguage"] = ("ភាសា / Language", "Language"),
        ["LblAppTheme"] = ("ពណ៌ផ្ទៃកម្មវិធី", "App Theme"),
        ["LblColorPalette"] = ("ក្ដារលាយពណ៌ (14 Color Palettes)", "Color Palette (14 Built-in Palettes)"),
        ["ThemeSystem"] = ("តាមប្រព័ន្ធ (System Default)", "System Default"),
        ["ThemeDark"] = ("ងងឹត (Dark)", "Dark"),
        ["ThemeLight"] = ("ភ្លឺ (Light)", "Light"),
        ["LblHintsSwitch"] = ("របារផ្លូវកាត់ (Ctrl+Shift+H)", "Shortcut Hints Bar (Ctrl+Shift+H)"),
        ["SwitchOn"] = ("បង្ហាញ", "Visible"),
        ["SwitchOff"] = ("លាក់", "Hidden"),
        ["LblPrimaryFont"] = ("ពុម្ពអក្សរចម្បង (Primary UI Font)", "Primary UI Font"),
        ["LblKhmerFont"] = ("ពុម្ពអក្សរខ្មែរជំនួយ (Khmer Fallback Font)", "Khmer Fallback Font"),
        ["LblFontSize"] = ("ទំហំអក្សរ", "Font Size"),
        ["LblKhmerLineHeight"] = ("គម្លាតបន្ទាត់ខ្មែរ (Khmer Line Height)", "Khmer Line Height"),
        ["LblKhmerPreview"] = ("ការមើលជាមុនអក្សរខ្មែរ (Live Preview)", "Live Khmer Preview"),
        ["KhmerInfoTitle"] = ("គាំទ្រយូនីកូដខ្មែរពេញលេញ", "Khmer Unicode & Coeng Subscript Verified"),
        ["KhmerInfoFallbackTitle"] = ("ប្រើប្រាស់ពុម្ពអក្សរខ្មែរជំនួយ AgentosUI", "Bundled AgentosUI Khmer Fallback Active"),
        ["KhmerInfoMsg"] = ("គាំទ្រអក្សរខ្មែរ ក (U+1780), ្ (U+17D2), ែ (U+17C2), ០ (U+17E0) ជាមួយ AgentosUI។", "Glyph coverage active for ក (U+1780), ្ (U+17D2), ែ (U+17C2), ០ (U+17E0) using AgentosUI."),
        ["LblDefaultFormat"] = ("ទម្រង់បង្ហាប់លំនាំដើម", "Default Archive Format"),
        ["LblDefaultLevel"] = ("កម្រិតបង្ហាប់លំនាំដើម", "Default Compression Level"),
        ["LblCustom7z"] = ("ទីតាំង 7z.exe ផ្ទាល់ខ្លួន (ជាជម្រើស)", "Custom 7z.exe Path (optional)"),
        ["SevenZipTitle"] = ("ស្ថានភាពកម្មវិធី 7-Zip", "7-Zip Engine Status"),
        ["SevenZipFoundPrefix"] = ("បានរកឃើញ 7z.exe នៅ៖", "Detected 7z.exe at:"),
        ["SevenZipMissingMsg"] = ("រកមិនឃើញ 7z.exe — កំពុងប្រើប្រាស់ប្រព័ន្ធ SharpCompress & .UZP/SFX ភ្ជាប់មកស្រាប់។", "7z.exe not found — using built-in SharpCompress & .UZP/SFX engines."),
        ["AccentBadge"] = ("ពណ៌សំខាន់", "Accent"),
        ["LblDefaultBinding"] = ("ការភ្ជាប់ផ្នែករឹងលំនាំដើម (Universal File Encryptor)", "Default Hardware Binding (Universal File Encryptor)"),
        ["ChkBios"] = ("System BIOS (Motherboard + BIOS + MachineGuid)", "System BIOS (Motherboard + BIOS + MachineGuid)"),
        ["ChkDisk"] = ("លេខសម្គាល់ថាសរឹង (Disk Drive Serial)", "Disk Drive Serial Number"),
        ["ChkBiosShort"] = ("System BIOS", "System BIOS"),
        ["ChkDiskShort"] = ("ថាសរឹង (Disk)", "Disk"),
        ["ChkBackupBak"] = ("បម្រុងទុកឯកសារដើមជា (*.bak) ជាលំនាំដើម", "Backup original files as (*.bak) by default"),
        ["LblThisPcId"] = ("លេខសម្គាល់ម៉ាស៊ីននេះ (ID Key Unlock):", "This PC's Machine ID (ID Key Unlock):"),
        ["LblThisPcIdShort"] = ("ID ម៉ាស៊ីននេះ៖", "PC ID:"),
        ["AboutDesc"] = (
            "កម្មវិធីបង្ហាប់ឯកសារ C# + WinUI 3 ទំនើប គាំទ្រ 7z/ZIP/RAR/TAR/.UZP (AES-256-GCM), SFX និងអ៊ិនគ្រីបជា EXE ភ្ជាប់ BIOS កុំព្យូទ័រ។",
            "Modern C# + WinUI 3 Archive Manager, .UZP AES-256-GCM Vault, SFX Builder, and Universal-File-Encryptor (PC BIOS Binding EXE) built on the Agentech UI Blueprint."),
        ["CopyrightLine1"] = ("រក្សាសិទ្ធិ © ដោយ agentech", "Copyright © by agentech"),
        ["CopyrightLine2"] = ("អភិវឌ្ឍដោយ agentos", "Developed by agentos"),

        // Encryptor Dialog
        ["EncryptorTitle"] = ("កម្មវិធីអ៊ិនគ្រីបឯកសារជា EXE (PC-Binding)", "Universal File Encryptor (EXE)"),
        ["TabConvert"] = ("បម្លែង និងអ៊ិនគ្រីប", "Convert & Encrypt"),
        ["TabCreatePw"] = ("បង្កើតពាក្យសម្ងាត់ដោះសោ", "Create Open Password"),
        ["TabSecurityCfg"] = ("ការកំណត់ផ្ទាំង និងសុវត្ថិភាព", "Dialog & Security Config"),
        ["BtnChooseFiles"] = ("ជ្រើសរើសឯកសារ...", "Choose files..."),
        ["BtnRemoveSelected"] = ("ដកធាតុដែលបានជ្រើស", "Remove selected"),
        ["BtnTestExe"] = ("សាកល្បង EXE", "Test Encrypted EXE"),
        ["BtnConvertEncrypt"] = ("បម្លែង និងអ៊ិនគ្រីប", "Convert and Encrypt"),
        ["LblEncKey"] = ("សោអ៊ិនគ្រីបពិសេស (Special Encryption Key)", "Special Encryption Key"),
        ["LblProductId"] = ("លេខសម្គាល់ផលិតផល (Product ID)", "Product ID (optional)"),
        ["ChkBackupShort"] = ("បម្រុងទុកឯកសារដើម (*.bak)", "Backup original (*.bak)"),
        ["LblEncMode"] = ("ជ្រើសរើសរបៀបអ៊ិនគ្រីប (របៀបបើកឯកសារដែលបានអ៊ិនគ្រីប)", "Choose encryption mode (How encrypted files can be opened)"),
        ["ModeNonPc"] = ("មិនភ្ជាប់កុំព្យូទ័រ — ពាក្យសម្ងាត់តែមួយប្រើបានគ្រប់កុំព្យូទ័រ", "Non-PC-Binding, All computers, One password — One open password works on all computers."),
        ["ModePcBinding"] = ("ភ្ជាប់កុំព្យូទ័រ — មួយកុំព្យូទ័រ មួយពាក្យសម្ងាត់ (ការពារដោយ BIOS/Disk)", "PC-Binding, One computer, One password — Each computer needs its own open password (BIOS/Disk)."),
        ["ModeFileToExe"] = ("បម្លែងជា EXE តែប៉ុណ្ណោះ — មិនចាំបាច់មានពាក្យសម្ងាត់", "File to EXE only — Convert files to self-running EXE, no password needed."),
        ["ModeOneTime"] = ("បញ្ចូលពាក្យសម្ងាត់តែម្តង — សម្រាប់ឯកសារដែលមាន Key និង Product ID ដូចគ្នា", "One-time password — Enter password once for files with the same Encryption Key and Product ID."),
        ["LblBindingCard"] = ("ភ្ជាប់ឯកសារទៅកុំព្យូទ័រអ្នកប្រើប្រាស់ (ការពារដោយ BIOS)", "Encrypt file binding to user's computer (BIOS Protection)"),
        ["LblOutputExe"] = ("ទីតាំងរក្សាទុកឯកសារ EXE", "Output Encrypted EXE Path"),
        ["LblOutputIcon"] = ("ជ្រើសរើសរូបតំណាង EXE (លំនាំដើមប្រើរូបតំណាង UniZip)", "Assign output file icon (defaults to UniZip icon)"),
        ["BtnDefaultIcon"] = ("រូបតំណាងលំនាំដើម", "Default icon"),
        ["KeygenHeading"] = ("បង្កើតពាក្យសម្ងាត់ដោះសោសម្រាប់អ្នកប្រើប្រាស់", "Create Open Password for Users"),
        ["KeygenKeyHeader"] = ("បញ្ចូលសោអ៊ិនគ្រីបពិសេស (Special Encryption Key) ដែលអ្នកបានប្រើ", "Enter the Special Encryption Key you used to encrypt the files"),
        ["KeygenFileIdHeader"] = ("បញ្ចូល File Key (ID Key Unlock) ដែលបង្ហាញពេលបើកឯកសារ EXE", "Enter the File Key (ID Key Unlock) shown when opening the encrypted EXE"),
        ["BtnUseThisPc"] = ("ប្រើ ID ម៉ាស៊ីននេះ", "Use This PC's ID"),
        ["ChkEnableLimit"] = ("បើកការកំណត់ចំនួនដងបើក និងកាលបរិច្ឆេទផុតកំណត់", "Enable opening count limit and password expiry date limit"),
        ["LblMaxOpens"] = ("ចំនួនដងបើកអតិបរមា (0 = មិនកំណត់)", "Maximum Opening Count (0 = unlimited)"),
        ["LblExpiryDate"] = ("កាលបរិច្ឆេទផុតកំណត់ពាក្យសម្ងាត់", "Password Expiry Date"),
        ["KeygenHint"] = (
            "អ្នកអាចកំណត់ចំនួនដងបើក ឬថ្ងៃផុតកំណត់សម្រាប់ពាក្យសម្ងាត់។ ពេលដល់កំណត់ ឯកសារនឹងមិនអាចបើកបានទេ។ មួយកុំព្យូទ័រ មួយពាក្យសម្ងាត់ — អ៊ិនគ្រីបតែម្តងប៉ុណ្ណោះ។",
            "You can set an opening count or expiry date for your open password. When the expiry condition arrives, the encrypted file will not open. One computer, one password — encrypt files only once."),
        ["BtnCreateOpenPw"] = ("បង្កើតពាក្យសម្ងាត់ដោះសោ", "Create Open Password"),
        ["LblOpenPwResult"] = ("ពាក្យសម្ងាត់ដោះសោគឺ៖", "Open Password is:"),
        ["LblDialogTitle"] = ("ចំណងជើងផ្ទាំងដោះសោ", "Unlock Dialog Title"),
        ["LblDialogHint"] = ("សារណែនាំលើផ្ទាំងដោះសោ", "Unlock Dialog Instruction Message"),
        ["LblHwDiag"] = ("ព័ត៌មានផ្នែករឹងម៉ាស៊ីននេះ", "Local Hardware Binding Diagnostics"),
        ["ValEncryptSelectFile"] = ("សូមជ្រើសរើសឯកសារ ឬថតយ៉ាងហោចណាស់មួយដើម្បីអ៊ិនគ្រីប។", "Please choose at least one file or folder to encrypt."),
        ["MsgOpenPwGenerated"] = ("បានបង្កើតពាក្យសម្ងាត់ដោះសោរួចរាល់! សូមចម្លងផ្ញើទៅអ្នកប្រើប្រាស់។", "Open Password generated! Copy and send it to the user."),
        ["MsgOpenPwCopied"] = ("បានចម្លងពាក្យសម្ងាត់ដោះសោទៅក្ដារតម្បៀតខ្ទាស់។", "Open Password copied to clipboard."),

        // Compress Dialog
        ["CompressTitle"] = ("បង្ហាប់ឯកសារ (7z / ZIP / TAR / UZP / SFX)", "Add to Archive"),
        ["LblArchiveOut"] = ("ឈ្មោះ និងទីតាំងឯកសារបង្ហាប់", "Archive name"),
        ["LblArchiveFmt"] = ("ទម្រង់បង្ហាប់", "Archive format"),
        ["LblArchiveLvl"] = ("កម្រិតបង្ហាប់", "Compression method"),
        ["LblArchivePw"] = ("ពាក្យសម្ងាត់អ៊ិនគ្រីប (ចាំបាច់សម្រាប់ .uzp, ជម្រើសសម្រាប់ 7z/ZIP/SFX)", "Set password (required for .uzp, optional for 7z/ZIP/SFX)"),
        ["ChkEncryptNames"] = ("អ៊ិនគ្រីបឈ្មោះឯកសារ (7z / SFX)", "Encrypt file names (7z / SFX)"),
        ["TabGeneral"] = ("ទូទៅ", "General"),
        ["TabFiles"] = ("ឯកសារ", "Files"),
        ["BtnAddFiles"] = ("បន្ថែមឯកសារ...", "Add Files..."),
        ["BtnAddFolder"] = ("បន្ថែមថត...", "Add Folder..."),
        ["BtnClearAll"] = ("សម្អាតទាំងអស់", "Clear"),
        ["LblDictSize"] = ("វចនានុក្រម", "Dictionary"),
        ["LblSplitVolumes"] = ("បំបែកភាគ", "Split size"),
        ["LblArchivingOptions"] = ("ជម្រើសបង្ហាប់", "Archiving options"),
        ["ChkDeleteAfter"] = ("លុបឯកសារដើមក្រោយបង្ហាប់", "Delete files after archiving"),
        ["ChkCreateSfx"] = ("បង្កើតឯកសារ SFX (.exe)", "Create SFX archive"),
        ["ChkCreateSolid"] = ("បង្កើត Solid archive (7z)", "Create solid archive"),
        ["ChkTestAfter"] = ("សាកល្បងឯកសារក្រោយបង្ហាប់", "Test archived files"),
        ["BtnSendToEncryptExe"] = ("ផ្ញើទៅ Encrypt-EXE (ចាក់សោ PC)...", "Send to Encrypt-EXE (PC-Binding)..."),
        ["ValAddAtLeastOne"] = ("សូមបន្ថែមឯកសារ ឬថតយ៉ាងហោចណាស់មួយដើម្បីបង្ហាប់។", "Please add at least one file or folder to archive."),
        ["ValOutputPathRequired"] = ("សូមបញ្ចូលឈ្មោះ និងទីតាំងឯកសារបង្ហាប់។", "Please specify an output archive path."),
        ["ValUzpPasswordRequired"] = ("ចាំបាច់ត្រូវបញ្ចូលពាក្យសម្ងាត់សម្រាប់ការអ៊ិនគ្រីប .uzp (AES-256-GCM)។", "A password is required for .uzp AES-256-GCM encryption."),
        ["ValSplitInputsRequired"] = ("សូមបញ្ចូលឯកសារដើម និងទីតាំងលទ្ធផល។", "Please specify both source and output paths."),

        // Hash / Split / Benchmark Dialogs
        ["HashTitle"] = ("ពិនិត្យកូដសម្គាល់ឯកសារ (Checksum / Hash)", "Checksum / Hash"),
        ["HashVerifyHeader"] = ("ផ្ទៀងផ្ទាត់ Hash (បិទភ្ជាប់កូដ Hash ដើម្បីប្រៀបធៀប)", "Verify / Compare Hash (paste expected hash)"),
        ["HashMismatch"] = ("មិនត្រូវគ្នាជាមួយកូដ Hash ណាមួយទេ។", "Does not match any computed hash."),
        ["SplitCombineTitle"] = ("បំបែក និងរួមបញ្ចូលឯកសារ (Split / Combine)", "Split & Combine Files"),
        ["SplitSourceHeader"] = ("ឯកសារដើម (ឬ .001 សម្រាប់រួមបញ្ចូល)", "Source File (or .001 for Combine)"),
        ["SplitOutputHeader"] = ("ថតរក្សាទុក (បំបែក) / ឯកសារលទ្ធផល (រួមបញ្ចូល)", "Output Folder (Split) / Output File (Combine)"),
        ["SplitVolSizeHeader"] = ("ទំហំភាគនីមួយៗ", "Split Volume Size"),
        ["BtnSplitFile"] = ("បំបែកឯកសារ", "Split File"),
        ["BtnCombineVolumes"] = ("រួមបញ្ចូល (.001)", "Combine Volumes (.001)"),
        ["BenchmarkTitle"] = ("វាស់ល្បឿនកុំព្យូទ័រ (UniZip Benchmark)", "UniZip Benchmark"),
        ["BenchThreads"] = ("ចំនួន CPU Threads", "CPU Threads"),
        ["BenchComp"] = ("ល្បឿនបង្ហាប់ (Compression)", "Compression Speed"),
        ["BenchDecomp"] = ("ល្បឿនពន្លា (Decompression)", "Decompression Speed"),
        ["BenchAes"] = ("ល្បឿនអ៊ិនគ្រីប AES-256-GCM", "AES-256-GCM Speed (.uzp / EXE)"),
        ["BenchRating"] = ("ពិន្ទុសរុប (Rating)", "Total Rating"),
        ["BenchRerun"] = ("សាកល្បងម្តងទៀត", "Run Again"),

        // Creating Archive Progress Window
        ["CreatingArchiveTitle"] = ("កំពុងបង្កើតឯកសារបង្ហាប់...", "Creating archive..."),
        ["ProgressAdding"] = ("កំពុងបន្ថែម", "adding"),
        ["ProgressEncryptingUzp"] = ("កំពុងអ៊ិនគ្រីប .uzp (AES-256-GCM)...", "encrypting .uzp (AES-256-GCM)..."),
        ["ProgressEncryptingExe"] = ("កំពុងអ៊ិនគ្រីប EXE (AES-256-GCM)...", "encrypting EXE (AES-256-GCM)..."),
        ["ProgressTesting"] = ("កំពុងសាកល្បងភាពត្រឹមត្រូវ...", "testing archive..."),
        ["ProgressDone"] = ("បានបញ្ចប់", "completed"),
        ["ProgressCanceled"] = ("ប្រតិបត្តិការត្រូវបានបោះបង់។", "Operation canceled."),
        ["LblElapsedTime"] = ("រយៈពេលកន្លងផុត", "Elapsed time"),
        ["LblTimeLeft"] = ("រយៈពេលនៅសល់", "Time left"),
        ["LblCompressionRatio"] = ("អត្រាបង្ហាប់", "Compression ratio"),
        ["LblProcessed"] = ("បានដំណើរការ", "Processed"),
        ["ExtractingTitle"] = ("កំពុងពន្លាឯកសារ...", "Extracting files..."),
        ["ProgressExtracting"] = ("កំពុងពន្លា", "extracting"),
        ["ProgressDecrypting"] = ("កំពុងឌិគ្រីប .uzp...", "decrypting .uzp..."),
        ["BtnBackground"] = ("ដំណើរការផ្ទៃខាងក្រោយ", "Background"),
        ["BtnPause"] = ("ផ្អាក", "Pause"),
        ["BtnResume"] = ("បន្ត", "Resume"),

        // Shortcuts Dialog
        ["ShortcutsTitle"] = ("ផ្លូវកាត់ក្តារចុច UniZip", "UniZip Keyboard Shortcuts"),
        ["ScAdd"] = ("បន្ថែម / បង្ហាប់ជា 7z, ZIP, TAR, UZP, SFX", "Add / Compress to 7z, ZIP, TAR, UZP, SFX"),
        ["ScExtract"] = ("ពន្លាឯកសារបង្ហាប់ដែលបានជ្រើស", "Extract selected archive"),
        ["ScEncryptExe"] = ("បើកកម្មវិធីអ៊ិនគ្រីបឯកសារជា EXE", "Open Universal File Encryptor (EXE)"),
        ["ScOpenPw"] = ("បើកផ្ទាំងបង្កើតពាក្យសម្ងាត់ដោះសោ", "Open Password Generator (File Key)"),
        ["ScTest"] = ("សាកល្បងភាពត្រឹមត្រូវនៃឯកសារបង្ហាប់", "Test archive integrity"),
        ["ScNewTab"] = ("បើកផ្ទាំងថ្មី (New Tab)", "Open a new browser tab"),
        ["ScCloseTab"] = ("បិទផ្ទាំងបច្ចុប្បន្ន (Close Tab)", "Close active tab"),
        ["ScNextTab"] = ("ប្តូរទៅផ្ទាំងបន្ទាប់ / មុន", "Switch to next / previous tab"),
        ["ScDualPane"] = ("បិទ/បើកផ្ទាំងពីរ (1×1 / 1×2 Dual Pane)", "Toggle Dual-Pane Split View (1×1 / 1×2)"),
        ["ScZoom"] = ("ពង្រីក / បង្រួម / កំណត់ទំហំអក្សរឡើងវិញ", "Zoom UI font in / out / reset"),
        ["ScParent"] = ("ត្រឡប់ទៅថតមេ", "Navigate to parent folder"),
        ["ScRefresh"] = ("ផ្ទុកទិន្នន័យឡើងវិញ", "Refresh current view"),
        ["ScSettings"] = ("បើកការកំណត់ UniZip", "Open UniZip Settings"),
        ["ScHints"] = ("បិទ/បើករបារផ្លូវកាត់ខាងក្រោម", "Toggle Shortcut Hints Bar"),
        ["ScShortcuts"] = ("បើកតារាងផ្លូវកាត់ក្តារចុច", "Open Keyboard Shortcuts"),
        ["ScHash"] = ("ពិនិត្យកូដ Hash (CRC-32 / CRC-64 / MD5 / SHA)", "Compute File Checksum / Hash"),
        ["ScRename"] = ("ប្តូរឈ្មោះឯកសារ ឬថត", "Rename selected file or folder"),
        ["ScNewFolder"] = ("បង្កើតថតថ្មី", "Create a new folder")
    };

    public static string Get(string key, AppLanguage lang)
    {
        if (Strings.TryGetValue(key, out var pair))
            return lang == AppLanguage.Khmer ? pair.Km : pair.En;
        return key;
    }

    public static string FormatSelected(int selected, int total, AppLanguage lang) =>
        lang == AppLanguage.Khmer
            ? $"បានជ្រើស {selected} / {total} ធាតុ"
            : $"{selected} / {total} object(s) selected";

    public static string FormatItemsForCompress(int count, AppLanguage lang) =>
        lang == AppLanguage.Khmer
            ? $"បានជ្រើស {count} ធាតុសម្រាប់បង្ហាប់។"
            : $"{count} item(s) selected for compression.";

    public static string FormatCopied(int count, AppLanguage lang) =>
        lang == AppLanguage.Khmer
            ? $"បានចម្លង {count} ធាតុ។"
            : $"Copied {count} item(s).";

    public static string FormatCut(int count, AppLanguage lang) =>
        lang == AppLanguage.Khmer
            ? $"បានកាត់ {count} ធាតុ។ ចុច Ctrl+V ក្នុងថតគោលដៅដើម្បីបិទភ្ជាប់។"
            : $"Cut {count} item(s). Press Ctrl+V in target folder to paste.";

    public static string FormatPasted(int count, AppLanguage lang) =>
        lang == AppLanguage.Khmer
            ? $"បានបិទភ្ជាប់ {count} ធាតុដោយជោគជ័យ។"
            : $"Pasted {count} item(s).";
}
