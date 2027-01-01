# AMWin-MusicPresence

AMWin 會在 Discord 桌面版顯示你正在聽的歌曲，並在 Apple Music 與 YouTube Music 之間自動切換。

**[下載最新版 EXE](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe)** · [下載簽章 .sig](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe.sig) · [下載校驗檔 .sha256](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe.sha256) · [最新版說明與全部附件](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest)

**系統需求**　Windows 11 24H2 或更新版本（x64）、Discord 桌面版。支援 Apple Music 的 Microsoft Store 版與 Chrome 網頁版，以及 YouTube Music 的 Chrome 分頁與 PWA。

> **初次安裝請用上方連結。** [發行倉庫](https://github.com/kkbox2a/AMWin-MusicPresence-Releases)提供最新版與後續更新。本倉庫負責開發、[版本紀錄](CHANGELOG.md)和[問題回報](https://github.com/kkbox2a/AMWin-MusicPresence/issues)。本倉庫 Releases 標示為 Latest 的 **v1.11.5** 僅供舊版自動更新過渡。

已安裝 AMWin？可直接使用程式內的「立即檢查更新」，無須重新安裝。

## 第一次安裝

1. 下載上方三個檔案，放進只有自己能寫入的固定資料夾。保留原檔名 `AMWin-MusicPresence.exe`、`AMWin-MusicPresence.exe.sig` 和 `AMWin-MusicPresence.exe.sha256`。
2. **首次執行前先核對 SHA-256。** 在該資料夾開啟 PowerShell，執行下方指令。若結果不是 `True` 或指令出錯，請勿執行 EXE。請回到[同一版本的發布頁](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest)重新下載三個檔案。

   ```powershell
   $file = '.\AMWin-MusicPresence.exe'
   $expected = ((Get-Content -LiteralPath "$file.sha256" -Raw).Trim() -split '\s+')[0]
   (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -eq $expected
   ```

3. 若正在使用舊版 AMWin-RP，請先結束它。若有使用 PreMiD，請停用其中的 YouTube Music 活動，避免重複顯示。
4. 啟動 Discord 桌面版，確認已允許分享活動，再執行 `AMWin-MusicPresence.exe`。不需要系統管理員權限。雙擊系統匣的 AMWin 圖示即可開啟設定。

### 播放與顯示設定

預設開啟兩種來源，同時播放時優先 Apple Music，可勾選「同時播放時優先顯示 YouTube Music」。暫停 YouTube Music 或失去匹配後，回到 Apple Music 或清除本程式的活動。可在設定中開啟隨 Windows 啟動。

單行狀態預設為歌曲名稱。若要切換，請到「設定 → Discord 動態 → Discord 狀態顯示內容」。這項偏好適用兩個音樂平台。

## YouTube Music 的 Chrome 擴充功能

每台電腦需各自設定。只使用 Apple Music 時可略過這一步。

1. 在 AMWin「一般」設定按「Chrome 安裝精靈與修復」→「開始設定」。程式會從 EXE 解出擴充功能，將目前使用者的 Chrome 原生訊息主機註冊到這份 EXE。移動 EXE 後請重新執行精靈。
2. 在播放音樂的 Chrome 設定檔打開 `chrome://extensions`，開啟開發人員模式，選「載入未封裝項目」，選擇上一步的資料夾（`%LOCALAPPDATA%\AMWin-MusicPresence\ChromeBridge\Extension`）。確認名稱為 AMWin · YouTube Music，ID 為 `fjeflhdjdhmknjicppmjmgangidfioag`。
3. 已經載入 1.0.0 或 1.0.1 的設定檔請在桌面更新完成、檔案已同步後到 `chrome://extensions` 按一次重新載入。確認顯示內建版本，以後同權限的升級可自動重新載入。
4. 若要停用，先在 Chrome 停用或移除，再關閉桌面程式並執行 `AMWin-MusicPresence.exe --remove-bridge`，重開程式。此時舊的第三方縮圖上傳偏好會重新生效，如不需要請先取消勾選。

## 自動更新（OTA）

- **自動檢查**　預設開啟「啟動時檢查更新，之後每 12 小時檢查一次」。程式啟動或重新開啟自動檢查後約 15 秒首次檢查。即使關閉排程，也可按「立即檢查更新」。
- **自動安裝**　預設會先詢問。若希望程式自行換檔並重啟，請勾選「自動安裝已簽章的更新並重啟（含測試版）」。每台電腦的設定各自獨立。
- **從舊版升級**　早於 v1.11.5 的版本先從本倉庫取得 v1.11.5 過渡版。重啟後，過渡版會從發行倉庫檢查後續更新。請讓程式完成兩段更新，無須手動更換金鑰或更新網址。

### 版本選擇與簽章

從 v1.11.5 起，程式會在發行倉庫的公開 Releases 中選取比本機版本新、符合 `v主版.次版.修訂` 格式的最高版本，包含符合格式的預發行版。手動下載連結則指向 GitHub 標示的 Latest。

SHA-256 可用來核對下載內容。自動更新時，AMWin 另以內嵌公鑰驗證版本標籤、執行檔雜湊與獨立的 RSA-PSS/SHA-256 簽章（`.sig`），並核對檔案版本。這套簽章用於 AMWin 更新驗證，EXE 未附 Windows Authenticode 簽章。

自 v1.12.2 起，新版啟動後會檢查既有的標準格式 `.sha256`。若校驗檔過期，程式會在本機驗證 EXE 和同版 `.sig` 後更新摘要。檔案缺失、格式不符或無法寫入時，請從對應版本的發布頁取得校驗檔。

發行倉庫僅保留最新版 EXE 供下載。歷史版本的 `.sig` 可讓已安裝的程式補回遺失的簽章，`.sha256` 和對應原始碼則供查核。若需特定版本的完整程式碼，請從[該版本的 Assets](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases) 下載 `source-<提交編號>.zip`。

### 更新後無法啟動

**從 v1.12.3 發起的 OTA 開始提供啟動保護。** 舊程序交出桌面控制權後會再等 12 秒。若新版在此期間以非零狀態退出，程式會記錄失敗版本、重新驗證備份並嘗試還原。正常退出、仍在執行或超過觀察期才崩潰時不會自動還原。從更舊版本首次升到 v1.12.3 時，仍由舊版更新程式處理。

還原後請保留 `AMWin-MusicPresence.exe.failed-update`，讓自動檢查略過失敗版本及更早版本。更高版本仍可正常更新。若要重試同一版本，按「立即檢查更新」並確認安裝。

若備份損壞、目錄無法寫入或未能自動還原，請先結束 AMWin，保留現有檔案與設定。使用 `AMWin-MusicPresence.exe.previous` 前，請從對應版本的發布頁取得同版 `.sig` 和 `.sha256`，依照上方安裝步驟核對備份。確認相符後再將備份放回原檔名 `AMWin-MusicPresence.exe`，並搭配同版簽章和校驗檔。請避免使用其他人也能寫入的共用資料夾。

## 播放辨識與排錯

- YouTube Music 支援 Chrome 分頁與 PWA。單一 Chrome 播放來源與擴充功能近期的唯一同名回報吻合時，優先用 Windows 的歌曲資訊與進度。找不到可靠影片 ID 時可顯示文字，但不會猜測縮圖或按鈕網址。
- 若沒有相符回報，平衡模式會比對分頁名與音訊標記。背景標題可能遭仿冒，嚴格模式會要求先核對來源。遇到漏判請先暫停其他播放分頁、確認擴充功能啟用，並到一般設定檢查連線。重啟主程式後可能需等下一次回報。
- Apple Music 網頁版請先選取播放分頁。背景切歌時進度可能是估計值，拖曳後可重新選取分頁校正。啟用封面會以歌名與演出者向 Apple 查詢，可能找到同名版本。
- 精靈僅在未設定且已啟用 YouTube Music 的首次啟動自動出現。Chrome 忽略內部網址時，程式會嘗試在新開的繁中或英文 Chrome 空白分頁中，透過 Windows UI 自動化輸入 chrome://extensions/。若未成功可手動輸入。多個設定檔共用本機連線，請確認播放的設定檔已安裝。
- 已註冊同一路徑的安裝可在「一般」開關擴充功能自動更新。核驗主程式簽章後才同步內建檔案，保留 Extension.previous。下一次版本回報時會要求重載。無法同步時可在精靈修復，修復會覆寫內建的三個檔案。

## 隱私與資料流

* Apple Music 沿用上游每 5 秒以 FlaUI 讀取桌面介面，透過 music.apple.com 查封面和連結。歌詞、Last.fm 與 ListenBrainz 沿用上游設定，僅適用於 Apple Music 桌面版。上游本機日誌可能包含歌曲資訊。
* 未啟用本機連線且選擇上傳時，可能將 Windows 縮圖裁切為 256×256 PNG 上傳到 tmpfiles.org，預計公開一小時，快取可能更久。封面和歌曲連結使用 YouTube 影片 ID，平台圖示來自 [Icons8](https://icons8.com/)。
* 活動透過本機 Discord IPC 傳送，不需要 Discord 密碼或 Token，無法控制遊戲排序。

### Chrome 擴充功能的資料流

擴充功能僅注入 https://music.youtube.com/，比對播放列和 Media Session，若缺少影片 ID，會在同一份文件中讀取播放器的影片 ID 並核對歌名。傳遞歌名、影片 ID 及文件識別碼。透過 Chrome Native Messaging 短暫啟動同一份 EXE，在同一使用者的 Windows 具名管道傳送，不開 TCP 連接埠。桌面程式仍會核對 Windows 播放來源和歌名，並只從格式合格的影片 ID 組成固定網域的封面和連結。啟用原生連線後即使原先勾選上傳，也不使用 tmpfiles.org。Discord 仍會取得顯示的曲目、連結和封面。擴充功能運作獨立於桌面開關，若不想讓它讀取歌名請在 Chrome 停用。請避免同時播放同名的不同版本，關閉分頁時殘留的配對可能保留最多 75 秒。

## 開發與建置

Windows x64、.NET 10 SDK、PowerShell 7 執行 `./BuildReleases.ps1`，輸出在 `artifacts/v版本號`。過渡版以 -Bridge 建置，限原 K1 持有者簽署。新版以 -Sign -KeyTool 指定另行保管的本機簽署工具。兩者均簽署 UTF-8 的版本標籤、換行 LF、完整執行檔的 SHA256 大寫十六進位值。請勿提交私鑰。自行分支需替換公鑰及更新網址，金鑰遺失須重新手動部署信任新公鑰的版本。

參閱[技術架構與回歸測試](TECHNICAL_DOCS.md)及 [OTA 信任過渡與發布規範](OTA-TRANSITION.md)。

### 診斷參數

診斷參數 `--mode-test` 回傳 0 表示平衡模式、30 表示嚴格模式。`--test` 檢查比對、優先序和版本，`--ui-test` 載入設定介面，`--probe` 只讀播放資訊。`--probe` 回傳 0 代表有歌曲網址及進度，1 缺網址，2 缺進度，3 兩者都缺，10 未匹配，13 發生例外。`--verify v主版.次版.修訂` 用旁邊的 .exe.sig 自我檢查，不能取代首次安裝前的獨立雜湊比對。

## 授權、原作者與贊助

[GPL-3.0](LICENSE) · [原作者 PKBeam / AMWin-RP](https://github.com/PKBeam/AMWin-RP/tree/v1.6.3)

2026-12-27 由 kkbox2a 從 [AMWin-RP v1.6.3](README-UPSTREAM.md) 修改。修改項目包括 YouTube Music 辨識、Discord 來源切換、獨立設定與捷徑、發行建置及簽章更新。保留上游授權與歷史，其他語言的原始文件僅描述上游版本。

內附的 [Discord RPC](ThirdParty/DiscordRPC/README.md) 源自 Lachee 的 discord-rpc-csharp，保留其 [MIT 授權與著作權聲明](ThirdParty/DiscordRPC/LICENSE)。

本倉庫的 [Ko-fi 贊助連結](https://ko-fi.com/PKBeam) 指向上游 AMWin-RP 原作者 **PKBeam**，款項由原作者收取。
