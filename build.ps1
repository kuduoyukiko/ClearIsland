$f='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$meta='C:\Program Files (x86)\Windows Kits\10\UnionMetadata\10.0.26100.0\Windows.winmd'
& "$f\csc.exe" /nologo /win32manifest:app.manifest /utf8output /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /target:winexe /optimize+ /platform:x64 /out:灵动岛新版.exe /r:"$meta" /r:"$f\System.Runtime.dll" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /codepage:65001 /r:System.Runtime.Serialization.dll Ring\*.cs Island.cs Weather.cs Location.cs Nearby.cs Symbols.cs Devices.cs Stats.cs Spectrum.cs Board.cs Floats.cs FloatTest.cs Edit.cs Avoid.cs TrayMenu.cs Adaptive.cs Efficiency.cs Motion.cs Alerts.cs QQNavigation.cs QQBubble.cs GameMode.cs Lyrics.cs OnlineLyrics.cs Mineradio.cs CloudMusic.cs PlayerClock.cs OtherPlayers.cs CloudWindow.cs Transport.cs /r:"$f\WPF\UIAutomationClient.dll" /r:"$f\WPF\UIAutomationTypes.dll" /win32icon:Island.ico /resource:Island.ico,Island.ico /resource:cities.bin,cities.bin
exit $LASTEXITCODE

















