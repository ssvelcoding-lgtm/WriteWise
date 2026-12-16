# WriteWise 1.1.0 for Windows x64

WriteWise checks US English in an offline desktop editor and in supported applications through Windows UI Automation. Extract the entire portable package to a short path such as C:\Tools\WriteWise. Double-click WriteWise.exe. Keep AI, Runtime, LanguageTool-6.6 and Source beside it. The portable package includes the local engines and model. No account, API key, cloud service or installation is required. The executable is unsigned.

## Offline rewriting in 1.1.0

WriteWise uses NVIDIA Nemotron 3 Nano 4B through llama.cpp on the CPU. When upgrading from 1.0.5, install the new GGUF file in AI as described in [THIRD-PARTY.md](THIRD-PARTY.md). The old Qwen file cannot replace it. GitHub source archives exclude the model and runtime binaries. Setup requires obtaining these files once. The editor never downloads them.

The first rewrite checks the model checksum. Each batch includes up to ten sentences with their surrounding context. WriteWise compares numbers, acronyms, bracketed references and common qualifiers. When those checks fail, it keeps the source sentence and may apply local corrections. The original and proposed text appear together. Review the wording and attribution before applying. A conservative result can look similar across modes. These checks cannot guarantee factual accuracy.

## First use

1. Choose **Sample**. The quick rules run immediately. The first full LanguageTool check can take several seconds. Click a proposed change to locate it. Accept, dismiss or undo. Dismissals last until the next text edit.
Style suggestions flag wordy phrases. Choose **Humanize this sentence** to compare the original with an editable offline rewrite. **Use this version** applies the sentence. Close the preview to discard it.

2. For an AI rewrite, select up to 3,000 characters, choose a style and click **Rewrite locally**. Choose **Humanize** and select **Light** to keep the sentence order, **Balanced** for clearer everyday wording, or **Strong** to request more restructuring. Review the editable preview. Close it to discard, or use the new version. The model can alter meaning, invent details or omit content. Tone is a simple keyword estimate.
3. Save a UTF-8 text copy before replacing a draft. No autosave. Full spelling and grammar checks cover drafts up to 12,000 UTF-16 units. Only issues with a proposed fix are displayed.
4. The close button hides the editor. Double-click the green W and quill icon labeled WriteWise in the Windows notification area to restore it. Right-click for **Stop live checking** or **Exit**.

## Other Windows applications

**Review in 5s** hides WriteWise. Within five seconds, switch to your app and focus a text field. Select a passage for a shorter review. If the provider does not expose a selection, the whole field may open. The source label tells you what was captured.

**Live in 5s** lets you switch to another app the same way. Confirm the process name. Focus a supported field and pause typing. A green review button appears near the field. Click it for the full editor. Underlines depend on the app reporting accurate text positions. The live permission applies to focused fields in that process, including its other windows. Use **Stop live** to turn it off. This permission is not retained across sessions.

When Windows allows global shortcuts, Ctrl+Alt+W reviews once, Ctrl+Alt+L starts or stops live mode, and Ctrl+Alt+E opens WriteWise. If registration fails, the editor reports the affected keys. When the default set is busy WriteWise tries Ctrl+Alt+Shift with W, L and E. Check the shortcut strip in the editor. The timed buttons and notification menu work independently of shortcut registration.

**Update field** asks before replacing an entire writable plain edit field. WriteWise checks its current value against the original. Avoid editing the target during an update. If verification fails, inspect the original before copying back. Notepad plain text documents with a writable RichEdit value are supported. For selections and other documents, use **Copy**, then paste in the original app. Only plain text is transferred.

Compatibility varies. Rich documents, browser canvases, remote desktops, elevated apps and custom editors may expose incomplete or no text. Some apps use different processes for their main window and text fields. In these cases use the editor or optional browser companion. This build has no dedicated Word or Google Docs integration.

## Privacy

- Enable live mode only for trusted writing applications. WriteWise checks the focused control via accessibility APIs, without a keyboard hook. Password controls and some sensitive labels are excluded. Applications can mislabel fields. Stop checking before handling secrets.
- Text is processed locally in memory. LanguageTool communicates over redirected process streams. Nemotron runs through llama.cpp in offline mode with a random named pipe for prompts. No WriteWise listening service, cloud API or telemetry. Other apps, including the Windows clipboard, may have their own sync features.
- Learn stores spelling exceptions in %LOCALAPPDATA%\WriteCraft\words.txt. Edit that file with WriteWise closed to remove entries. Saved drafts and clipboard copies are user initiated.
- The optional Browser folder contains a separate Chromium extension and web editor. See Browser/README.md. Its quick rules are smaller than the desktop engines.

## Build and test

The approved logo is in Assets. The build embeds the multi-size ICO and the editor PNG into the executable. Assets/IconExport.cs regenerates the icon files when compiled with System.Drawing and run from this folder.

The desktop app uses WPF on Windows x64 with .NET Framework 4.8. Run Build.ps1 in PowerShell to rebuild WriteWise.exe using the framework C# compiler. The included Proof.class can be regenerated using a JDK 17 or newer from the package root.

    javac --release 17 -encoding UTF-8 -cp "LanguageTool-6.6;LanguageTool-6.6/libs/*" Source/Proof.java
    .\Build.ps1
    Start-Process .\WriteWise.exe -ArgumentList '--smoke' -Wait
    Start-Process .\WriteWise.exe -ArgumentList '--test' -Wait
    node Browser/test.js

The smoke test opens the editor invisibly and closes it. The native tests launch sample windows, exercise the offline engines and update test controls, then write test-results.txt. They do not edit your applications. Shortcut registration is diagnostic. Test with your own target apps before relying on live checks.

Source-only builds require the external folders listed in THIRD-PARTY.md for full functionality. The executable's built-in quick rules and browser companion can run separately.

## License

The WriteWise source is MIT licensed. External software, dictionaries and model weights retain their own terms. See THIRD-PARTY.md for versions, sources and notices.




