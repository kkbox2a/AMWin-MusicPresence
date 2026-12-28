# 掌機唯讀取樣

在 Windows x64 專案根目錄使用 Windows PowerShell 編譯。

```powershell
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('/nologo','/platform:x64',"/r:$f\System.Runtime.dll","/r:$env:windir\System32\WinMetadata\Windows.Foundation.winmd","/r:$env:windir\System32\WinMetadata\Windows.Media.winmd","/r:$f\System.Runtime.WindowsRuntime.dll")
& "$f\csc.exe" @refs /out:Tools\QuietCheck.exe Tools\QuietCheck.cs Tools\ReadOnly.cs
.\Tools\QuietCheck.exe 0
```

0 只查一次。指定 1 到 720 分鐘時，約每五秒在 Results 寫入 UTC 樣本。開始前預設的三種輸出角色都必須靜音。偵測到輸出切換、解除靜音或讀取靜音失敗會停止取樣，工具不會暫停播放器或調整音量，亦無法保證兩筆之間的狀態。

即使靜音，遠端音訊也會回報 REMOTE_OUTPUT。未提供類型或類型不屬於揚聲器、耳機、耳麥的端點會回報 UNVERIFIED_OUTPUT。兩者在啟動時都回傳 2，監測中則停止並回傳 3。類型取自 [Windows 裝置屬性](https://learn.microsoft.com/en-us/windows/win32/coreaudio/pkey-audioendpoint-formfactor)。MUTED 仍需配合實體路由確認，虛擬驅動程式也可能自稱揚聲器。僅替換原始碼時，須先依上面指令重新編譯工具。

### 有人值守的 RDP 短測

預設仍拒絕遠端輸出。接收端的實體靜音狀態無法從遠端工作階段讀取。操作人員須先確認兩端 Windows 已靜音、所有播放應用使用同一路由，並能隨時暫停。每次重連都要重新確認。僅在符合上述條件時明確指定：

```powershell
.\Tools\QuietCheck.exe 0 --rdp-receiver-muted
.\Tools\QuietCheck.exe 5 --rdp-receiver-muted
```

上限 10 分鐘，取樣間隔約一秒加上讀取時間。僅限作用中的 RDP 工作階段、唯一啟用的輸出端點、三個預設角色均指向該遠端端點且均靜音。RDP_MUTED_RECEIVER_ATTESTED 代表接收端由操作人員確認，不能作為本機實體輸出或無人長測的證據。若路由、連線、接收端靜音狀態改變或取樣停止，立即暫停播放。工具不能偵測兩次取樣之間的變化、接收端變更，也不會替你停止播放。

可在上述 PowerShell 工作階段執行離線分類測試。

```powershell
& "$f\csc.exe" @refs /out:Tools\OutputTest.exe Tools\ReadOnly.cs tests\OutputTest.cs
if ($LASTEXITCODE -eq 0) { .\Tools\OutputTest.exe }
```

媒體欄只涵蓋 Apple Music Windows 與 Chrome 的播放中工作階段。IDLE 代表當次未找到相符來源。網頁可能只回報進度基準點、零長度或未知時間。程序數包含短暫的橋接程序。

在根目錄以 Node.js 執行離線擴充功能測試。

```sh
node tests/ytm-player.cjs
node tests/ytm-transitions.cjs
node tests/ytm-async.cjs
node tests/ytm-heartbeat.cjs
```

心跳測試約需 30 秒。以候選版執行 `--wizard-wait-test` 會在獨立診斷程序等待 31.5 秒，檢查未收到回報時精靈是否仍提示重試。此模式不執行安裝、註冊或播放。
