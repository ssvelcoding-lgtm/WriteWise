# Offline components

These components are separate from WriteWise's MIT-licensed source. The portable build includes them locally. No download is performed at runtime.

| Folder | Upstream | Distribution and source |
| --- | --- | --- |
| LanguageTool-6.6 | LanguageTool standalone 6.6 | [Distribution](https://languagetool.org/download/LanguageTool-6.6.zip) · [Source](https://github.com/languagetool-org/languagetool/tree/v6.6) · LGPL and separate dictionary/library terms in COPYING.txt, README.md and third-party-licenses |
| Runtime | Eclipse Temurin OpenJDK JRE 17.0.21.1+2 Windows x64 HotSpot | [Releases](https://github.com/adoptium/temurin17-binaries/releases) · [OpenJDK source revision](https://github.com/adoptium/jdk17u/tree/41b754a57540) · [Build scripts](https://github.com/adoptium/temurin-build/tree/8d9fd6fa96e5066571a13823b07c2934e5958d8b) · see Runtime/legal, NOTICE and release |
| AI | llama.cpp CPU build b7560 | [Binaries](https://github.com/ggml-org/llama.cpp/releases/download/b7560/llama-b7560-bin-win-cpu-x64.zip) · [Source](https://github.com/ggml-org/llama.cpp/tree/b7560) · MIT and bundled notices in AI/LICENSE* |
| AI/NVIDIA-Nemotron-3-Nano-4B-Q4_K_M.gguf | NVIDIA Nemotron 3 Nano 4B, Unsloth Q4_K_M | [Weights](https://huggingface.co/unsloth/NVIDIA-Nemotron-3-Nano-4B-GGUF/blob/main/NVIDIA-Nemotron-3-Nano-4B-Q4_K_M.gguf) · [Model card](https://huggingface.co/nvidia/NVIDIA-Nemotron-3-Nano-4B-BF16) · [NVIDIA Nemotron Open Model License](https://www.nvidia.com/en-us/agreements/enterprise-software/nvidia-nemotron-open-model-license/) |

To reconstruct the portable layout, extract LanguageTool with its top-level directory. Place the JRE contents directly in Runtime with bin/java.exe under it. Copy llama-completion.exe, DLLs and license files from the llama.cpp archive into AI. Place NVIDIA-Nemotron-3-Nano-4B-Q4_K_M.gguf in AI under its original filename. Verify its SHA-256 below. Keep upstream licenses with their components.

SHA-256 of inputs used in this build

    LanguageTool-6.6.zip   53600506B399BB5FFE1E4C8DEC794FD378212F14AAF38CCEF9B6F89314D11631
    Temurin JRE zip        739D8F2FD286DC2736D55CC8C9260980BAEFD275AD48CDA242335BB0F08E0795
    llama.cpp CPU zip      B8411EF011F9FD86148F0B22463211B522F95FC033193CF27BDA4DDDE2960A45
    Nemotron weights       e515c9ceb10ae503db22a201fade92167f757510d1247a65987f8b6ae9e296e7

