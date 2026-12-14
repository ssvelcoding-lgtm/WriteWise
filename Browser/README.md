# WriteCraft 1.0 browser companion

An independent, offline English proofreading prototype. MIT licensed. No build, account, server, model download or API key required.

## Start

Extract the ZIP and open index.html in a modern desktop browser. Choose Try sample or paste a draft. Click a proposed change to select the relevant text. Accept edits individually or dismiss them. Undo edit restores recent accepted changes, up to 25. Manual typing resets this history and dismissals.

Save .txt downloads a new UTF-8 copy. Verify the download before closing. The browser may still warn that the document changed because the editor cannot confirm that the download completed. No autosave. Copy uses the clipboard.

## Optional Chromium extension

In Chrome or Edge, open the extensions manager, enable Developer mode, choose Load unpacked and select the extracted folder containing manifest.json. Click its toolbar icon to toggle quick checks on the current page. On unsupported pages it may open the standalone editor. Select text on a webpage and right-click to review it in a new tab. Copy your changes back manually.

The contextMenus permission adds the selection command. The storage permission lets the extension pass the selected text through browser session storage. It removes the entry after retrieval. If the new tab never loads, an entry can remain until the browser session ends. The activeTab and scripting permissions run the bundled quick rules on demand on the current page. They support ordinary text inputs, textareas and simple unformatted contenteditable text. Stop checking before entering sensitive information. No access to all sites is requested. The desktop app provides the full LanguageTool and AI features.

## Development

- engine.js implements analyze(text). Each suggestion has UTF-16 start and exclusive end indices, source text, replacement, category, title and reason. Earlier rules win overlaps.
- ui.js renders text safely using text nodes and a synchronized highlight layer. style.css supplies the layout. Keep test.html in sync with index.html except for its test script and title.
- Run node test.js for engine tests. Open test.html in a browser for sample, accept, undo, dismissal and filter checks. Look for Tests passed in the footer. Test extension selection transfer separately.

The rules cover a small set of common English errors. They can miss mistakes or flag correct writing. Review each change. Use short plain-text drafts. Rich text, system-wide integration, contextual AI and broad dictionary coverage are outside this version.

