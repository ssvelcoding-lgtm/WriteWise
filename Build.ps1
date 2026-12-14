$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
  $framework="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
  $refs=@('WindowsBase','PresentationFramework','PresentationCore','UIAutomationClient','UIAutomationTypes') | ForEach-Object {"/reference:$framework\WPF\$_.dll"}
  $sources=Get-ChildItem Source -Filter *.cs | ForEach-Object {$_.FullName}
  & "$framework\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /out:WriteCraft.exe /win32icon:Assets\WriteCraft.ico /resource:Assets\WriteCraft.ico,WriteCraft.ico /resource:Browser\icon256.png,WriteCraft.png /resource:Source\Editor.xaml,Editor.xaml /reference:System.Xaml.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll @refs @sources
  if($LASTEXITCODE -ne 0){throw 'Build failed'}
} finally {Pop-Location}
