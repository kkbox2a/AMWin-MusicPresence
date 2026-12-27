# 掌機唯讀取樣

在 Windows x64 專案根目錄使用 Windows PowerShell 編譯。

```powershell
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('/nologo','/platform:x64',"/r:$f\System.Runtime.dll","/r:$env:windir\System32\WinMetadata\Windows.Foundation.winmd","/r:$env:windir\System32\WinMetadata\Windows.Media.winmd","/r:$f\System.Runtime.WindowsRuntime.dll")
& "$f\csc.exe" @refs /out:Tools\QuietCheck.exe Tools\QuietCheck.cs Tools\ReadOnly.cs
.\Tools\QuietCheck.exe 0
```

0 只查一次。指定 1 到 720 分鐘時，約每五秒在 Results 寫入 UTC 樣本。開始前預設的三種輸出角色都必須靜音。偵測到輸出切換、解除靜音或讀取靜音失敗會停止取樣，工具不會暫停播放器或調整音量，亦無法保證兩筆之間的狀態。

媒體欄只涵蓋 Apple Music Windows 與 Chrome 的播放中工作階段。IDLE 代表當次未找到相符來源。網頁可能只回報進度基準點、零長度或未知時間。程序數包含短暫的橋接程序。

在根目錄以 Node.js 執行離線擴充功能測試。

```sh
node tests/ytm-player.cjs
node tests/ytm-transitions.cjs
```
