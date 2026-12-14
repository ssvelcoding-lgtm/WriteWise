# Offline components

These components are separate from WriteCraft's MIT-licensed source. The portable build includes them locally. No download is performed at runtime.

| Folder | Upstream | Distribution and source |
| --- | --- | --- |
| LanguageTool-6.6 | LanguageTool standalone 6.6 | [Distribution](https://languagetool.org/download/LanguageTool-6.6.zip) · [Source](https://github.com/languagetool-org/languagetool/tree/v6.6) · LGPL and separate dictionary/library terms in COPYING.txt, README.md and third-party-licenses |
| Runtime | Eclipse Temurin OpenJDK JRE 17.0.21.1+2 Windows x64 HotSpot | [Releases](https://github.com/adoptium/temurin17-binaries/releases) · [OpenJDK source revision](https://github.com/adoptium/jdk17u/tree/41b754a57540) · [Build scripts](https://github.com/adoptium/temurin-build/tree/8d9fd6fa96e5066571a13823b07c2934e5958d8b) · see Runtime/legal, NOTICE and release |
| AI | llama.cpp CPU build b7560 | [Binaries](https://github.com/ggml-org/llama.cpp/releases/download/b7560/llama-b7560-bin-win-cpu-x64.zip) · [Source](https://github.com/ggml-org/llama.cpp/tree/b7560) · MIT and bundled notices in AI/LICENSE* |
| AI/qwen.gguf | Qwen2.5-0.5B-Instruct-GGUF, Q4_K_M | [Model and weights](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/tree/9217f5db79a29953eb74d5343926648285ec7e67) · Apache 2.0 in AI/LICENSE-Qwen |

To reconstruct the portable layout, extract LanguageTool with its top-level directory. Place the JRE contents directly in Runtime with bin/java.exe under it. Copy llama-completion.exe, DLLs and license files from the llama.cpp archive into AI. Rename the Q4_K_M weight file to qwen.gguf. Keep upstream licenses with their components.

SHA-256 of inputs used in this build

    LanguageTool-6.6.zip   53600506B399BB5FFE1E4C8DEC794FD378212F14AAF38CCEF9B6F89314D11631
    Temurin JRE zip        739D8F2FD286DC2736D55CC8C9260980BAEFD275AD48CDA242335BB0F08E0795
    llama.cpp CPU zip      B8411EF011F9FD86148F0B22463211B522F95FC033193CF27BDA4DDDE2960A45
    Qwen weights           74A4DA8C9FDBCD15BD1F6D01D621410D31C6FC00986F5EB687824E7B93D7A9DB
