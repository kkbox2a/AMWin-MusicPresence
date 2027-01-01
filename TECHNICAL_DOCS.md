# AMWin-MusicPresence 技術架構

本文依據 [v1.12.4 原始碼](AMWin-RichPresence) 與內建 Chrome 擴充功能 1.1.13。安裝與隱私設定見 [README](README.md)，版本差異見[版本紀錄](CHANGELOG.md)。

## 從播放來源到 Discord

[App.xaml.cs](AMWin-RichPresence/App.xaml.cs) 彙整各來源的最新播放資料，再由 `RefreshPresence` 決定要送到 Discord 的活動。查不到封面、連結或進度時，仍可能有足夠資訊顯示歌名。

| 來源 | 播放辨識 | 封面、連結與進度 |
|---|---|---|
| Apple Music 桌面版 | [AppleMusicClientScraper](AMWin-RichPresence/AppleMusicClientScraper.cs) 透過 FlaUI 和 Windows UI Automation 讀取播放器控制項。 | [AppleMusicWebScraper](AMWin-RichPresence/AppleMusicWebScraper.cs) 查詢 Apple Music。設定 Last.fm API 金鑰後，封面與曲長可先查 Last.fm，查不到再回到 Apple Music。 |
| Apple Music 網頁版 | [AppleMusicBrowser](AMWin-RichPresence/AppleMusicBrowser.cs) 比對 Windows 媒體工作階段、Chrome 分頁、曲名與播放器進度。 | 依地區向 Apple iTunes Search 查詢。背景播放時可估算進度，重新取得有效的播放器位置後再校正。無法確認歌曲版本時略過不可靠的連結或封面。 |
| YouTube Music 分頁及 PWA | [YouTubeMusic](AMWin-RichPresence/YouTubeMusic.cs) 比對 Windows 媒體資料與 Chrome 播放來源，可搭配擴充功能取得影片 ID。 | 用核對過的影片 ID 產生封面和聆聽連結。先前活動沒有連結時，取得連結後約 5.5 秒及首次補送後約 7.5 秒各補送一次最新活動。相同連結的專輯或藝人修訂不會重設計時。未啟用本機橋接、缺少影片網址且使用者已選擇上傳時，才可能透過 [CoverHost](AMWin-RichPresence/CoverHost.cs) 上傳縮圖。 |

Apple Music 桌面版正在播放時優先於網頁版。若 Apple Music 與 YouTube Music 同時播放，依「同時播放時優先顯示 YouTube Music」決定來源。Discord 同步開關和暫停時顯示設定再決定活動是否可見。

### 背景偵測與換曲

兩個網頁偵測器共用 [MediaSessions](AMWin-RichPresence/MediaSessions.cs)。自 v1.12.1 起，程式重用 Windows 媒體管理器，每次取樣仍重新取得工作階段清單。這樣可減少連續建立管理器造成的 CPU 負載，也能辨識新開啟或已關閉的播放器。讀取失敗時會清掉管理器參照，供後續取樣重新建立。

若先前已顯示的網頁來源仍啟用，換曲時卻暫時沒有可顯示的歌曲，`TrackGap` 最多保留原活動 2.2 秒，並將該來源的輪詢等待縮短至 180 毫秒。新歌可用時直接替換，逾時仍無資料就清除。關閉 Discord 同步時不等待。

## Chrome 本機橋接

1. [player.js](Chrome/player.js) 在 `music.youtube.com` 比對播放列與 Media Session。[worker.js](Chrome/worker.js) 必要時在同一份文件查詢播放器，核對歌名與影片 ID。
2. Chrome Native Messaging 短暫啟動同一份 EXE。[ChromeBridge](AMWin-RichPresence/ChromeBridge.cs) 透過限目前使用者的 Windows 具名管道，把回報交給常駐程式。這條路徑不開 TCP 連接埠。啟用橋接時停用第三方縮圖上傳。
3. [ChromeUpdate](AMWin-RichPresence/ChromeUpdate.cs) 讀取內嵌的 [manifest.json](Chrome/manifest.json) 取得版本。自動同步前先驗證主程式並核對註冊路徑。替換時保留 `Extension.previous`，再透過版本回報要求重載。

若檔案已更新但顯示「等待 Chrome 回報」，請分別檢查磁碟版本、播放用設定檔的啟用狀態與最新回報。多個 Chrome 設定檔可共用橋接。收到某個設定檔的版本回報，無法證明其他設定檔均已更新，也無法證明 Discord 已顯示歌曲。

## Discord 連線與重新同步

[AppleMusicDiscordClient](AMWin-RichPresence/AppleMusicDiscordClient.cs) 組合歌名、演出者、時間戳、圖片與按鈕，透過本機 Discord IPC 傳送。連結比歌名晚到時，程式可限次重送活動。

[內附的 Discord RPC](ThirdParty/DiscordRPC/README.md) 在 Discord 連線就緒時只送出最後一次要求的活動或清除指令，避免重播斷線期間的舊歌。正常退出且管道仍可用時，先送出清除指令再關閉連線。

## OTA 更新與復原

| 已安裝版本 | 自身簽章來源 | 後續更新來源 |
|---|---|---|
| 早於 v1.11.5 | 原倉庫 K1，依當時版本支援程度而定 | 原倉庫 K1，先取得 v1.11.5 |
| v1.11.5 過渡版 | 原倉庫 K1 | [發行倉庫](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases) K2 |
| v1.12.0 起 | 發行倉庫 K2 | 發行倉庫 K2 |

[Constants.cs](AMWin-RichPresence/Constants.cs) 定義來源，[Updates.cs](AMWin-RichPresence/Updates.cs) 負責選版、下載、驗簽與替換。從過渡版起，程式在公開 Releases 第一頁選取高於本機且至少為 v1.12.0 的最高合格版本。純數字格式的預發行標籤也可能入選。手動下載則使用 GitHub Latest。

安裝前會用內嵌公鑰驗證版本標籤與 EXE 雜湊的 RSA-PSS/SHA-256 簽章，再核對檔案版本。替換時將舊 EXE 保存為 `.previous`。若替換或建立新程序時拋出例外，程式會嘗試還原。自 v1.12.3 起，安裝前也會驗證執行中的版本並持有其簽章，以供還原。

[UpdateRecovery](AMWin-RichPresence/UpdateRecovery.cs) 只監看本次 OTA 建立的子程序。舊程序在 WPF 關閉並釋放桌面互斥鎖後等待 12 秒。若子程序以非零狀態退出，先在安裝目錄記錄失敗標籤，再嘗試重新取得桌面互斥鎖。若已有其他常駐程序、無法記錄標籤或檔案驗證失敗，便停止還原。驗證通過時，程式以已核對的備份副本及原簽章復原，嘗試修復標準格式的校驗檔，然後只重新啟動一次。觀察期內不會強制終止仍在執行的程式。

自動檢查會略過失敗標籤及以下版本，手動確認重試仍需正常驗簽。舊版首次升到 v1.12.3 不具備這項監看能力。詳見 [README 的復原步驟](README.md#更新後無法啟動)。

[UpdateSchedule](AMWin-RichPresence/UpdateSchedule.cs) 在啟用後等待 15 秒，之後每次檢查完成再等待 12 小時。停用會取消目前排程，替換前也會再次確認該次自動更新仍有效。手動檢查獨立於排程。

手動下載的 `.sha256` 只適用於同一次發行的 EXE。自 v1.12.2 起，新程序啟動後會比對標準格式的既有摘要與本機 `.sig`。若兩者不符，程式才會讀取完整 EXE 並驗簽，驗證成功後才替換摘要。這也涵蓋從舊程式升級後留下的過期摘要。重新核對時請使用實際安裝版本對應的校驗檔。詳見 [OTA 過渡與發布規範](OTA-TRANSITION.md)。

## 回歸測試入口

| 變更範圍 | 對應測試 |
|---|---|
| Chrome 換曲、回報、重載 | [tests](tests) 下的 `ytm-*.cjs` 使用模擬環境。實機回歸另需確認播放設定檔與 Discord 觀察結果。 |
| Windows 媒體管理器、桌面常駐 | [MediaSessions](tests/MediaSessions) 與 [DesktopInstance](tests/DesktopInstance) |
| Discord 重新連線及清除 | [RpcReconnect](tests/RpcReconnect) |
| 啟動失敗還原 | [UpdateRecovery](tests/UpdateRecovery/Run.ps1) 使用兩個隔離的測試版本與一次性測試金鑰，模擬更新來源並啟動實際 Windows 子程序。 |
| OTA 來源、簽章與版本選擇 | [OtaTransition](tests/OtaTransition) 使用固定歷史檔案。新版本另需驗證實際下載、重啟與設定保留。 |
