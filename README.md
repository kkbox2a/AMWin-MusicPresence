# AMWin-MusicPresence

在 Discord 桌面版顯示 Apple Music（Microsoft Store 或 Chrome 網頁版）與 YouTube Music（Google Chrome）播放狀態。Windows 11 24H2 或更新版本，x64 測試版。

[下載最新版 AMWin-MusicPresence.exe](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest/download/AMWin-MusicPresence.exe) · [最新版簽章、校驗碼與原始碼](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest) · [版本紀錄](CHANGELOG.md) · [原作者 PKBeam / AMWin-RP](https://github.com/PKBeam/AMWin-RP/tree/v1.6.3) · [GPL-3.0](LICENSE)

## 第一次使用

1. 結束舊版 AMWin-RP，停用 PreMiD 的 YouTube Music 活動，避免重複。Discord 桌面版需允許分享活動。
2. 將 AMWin-MusicPresence.exe 放在個人可寫入的固定資料夾，不用系統管理員權限。首次下載用 PowerShell 的 Get-FileHash 核對 SHA256。沒有 Windows Authenticode 簽章。
3. 啟動後雙擊系統匣圖示。預設開啟兩種來源，同時播放時優先 Apple Music，可勾選「同時播放時優先顯示 YouTube Music」。暫停 YouTube Music 或失去匹配後，回到 Apple Music 或清除本程式的活動。可在設定中開啟隨 Windows 啟動。
4. 希望各台自動更新，請保留啟動檢查並勾選「自動安裝已簽章的更新並重啟」。每台首次安裝一次，設定各自獨立。未勾選時會先詢問。也能手動按「立即檢查更新」。

單行狀態預設為歌曲名稱。若要切換，請到「設定 → Discord 動態 → Discord 狀態顯示內容」。這項偏好適用兩個音樂平台。

### 每台電腦首次設定

1. 透過 OTA 或下載已核對的 EXE，放在固定的個人資料夾。在一般設定按「Chrome 安裝精靈與修復」→「開始設定」。程式會從 EXE 內解出擴充功能，將目前使用者的 Chrome 原生訊息主機註冊到這份 EXE。移動 EXE 後請重新按一次。
2. 在播放音樂的 Chrome 設定檔打開 chrome://extensions，開啟開發人員模式，選「載入未封裝項目」，選擇上一步的資料夾（%LOCALAPPDATA%\AMWin-MusicPresence\ChromeBridge\Extension）。確認名稱為 AMWin · YouTube Music，ID 為 fjeflhdjdhmknjicppmjmgangidfioag。
3. 已經載入 1.0.0 或 1.0.1 的設定檔請在桌面更新完成、檔案已同步後到 chrome://extensions 按一次重新載入。確認顯示內建版本，以後同權限的升級可自動重新載入。
4. 若要停用，先在 Chrome 停用或移除，再關閉桌面程式並執行 AMWin-MusicPresence.exe --remove-bridge，重開程式。此時舊的第三方縮圖上傳偏好會重新生效，如不需要請先取消勾選。

### 資料流

擴充功能僅注入 https://music.youtube.com/，比對播放列和 Media Session，若缺少影片 ID，會在同一份文件中讀取播放器的影片 ID 並核對歌名。傳遞歌名、影片 ID 及文件識別碼。透過 Chrome Native Messaging 短暫啟動同一份 EXE，在同一使用者的 Windows 具名管道傳送，不開 TCP 連接埠。桌面程式仍會核對 Windows 播放來源和歌名，並只從格式合格的影片 ID 組成固定網域的封面和連結。啟用原生連線後即使原先勾選上傳，也不使用 tmpfiles.org。Discord 仍會取得顯示的曲目、連結和封面。擴充功能運作獨立於桌面開關，若不想讓它讀取歌名請在 Chrome 停用。請避免同時播放同名的不同版本，關閉分頁時殘留的配對可能保留最多 75 秒。

## 播放辨識與排錯

- YouTube Music 支援 Chrome 分頁與 PWA。單一 Chrome 播放來源與擴充功能近期的唯一同名回報吻合時，優先用 Windows 的歌曲資訊與進度。找不到可靠影片 ID 時可顯示文字，但不會猜測縮圖或按鈕網址。
- 若沒有相符回報，平衡模式會比對分頁名與音訊標記。背景標題可能遭仿冒，嚴格模式會要求先核對來源。遇到漏判請先暫停其他播放分頁、確認擴充功能啟用，並到一般設定檢查連線。重啟主程式後可能需等下一次回報。
- Apple Music 網頁版請先選取播放分頁。背景切歌時進度可能是估計值，拖曳後可重新選取分頁校正。啟用封面會以歌名與演出者向 Apple 查詢，可能找到同名版本。
- 精靈僅在未設定且已啟用 YouTube Music 的首次啟動自動出現。Chrome 忽略內部網址時，程式會嘗試在新開的繁中或英文 Chrome 空白分頁中，透過 Windows UI 自動化輸入 chrome://extensions/。若未成功可手動輸入。多個設定檔共用本機連線，請確認播放的設定檔已安裝。
- 已註冊同一路徑的安裝可在「一般」開關擴充功能自動更新。核驗主程式簽章後才同步內建檔案，保留 Extension.previous。下一次版本回報時會要求重載。無法同步時可在精靈修復，修復會覆寫內建的三個檔案。

## 來源與隱私

* Apple Music 沿用上游每 5 秒以 FlaUI 讀取桌面介面，透過 music.apple.com 查封面和連結。歌詞、Last.fm 與 ListenBrainz 沿用上游設定，僅適用於 Apple Music 桌面版。上游本機日誌可能包含歌曲資訊。
* 未啟用本機連線且選擇上傳時，可能將 Windows 縮圖裁切為 256×256 PNG 上傳到 tmpfiles.org，預計公開一小時，快取可能更久。封面和歌曲連結使用 YouTube 影片 ID，平台圖示來自 [Icons8](https://icons8.com/)。
* 活動透過本機 Discord IPC 傳送，不需要 Discord 密碼或 Token，無法控制遊戲排序。

## 更新與建置

v1.11.5 過渡版起，啟動 15 秒後及每 12 小時檢查 AMWin-MusicPresence-Releases 倉庫的 GitHub Releases，包含預發行版，讀取 v主版.次版.修訂 格式的較新版本。更新時核對內嵌公鑰、RSA-PSS/SHA-256 簽章與執行檔版本。保留上一版為 .exe.previous。若新版無法正常開啟，關閉程式並將新版移開，將備份改回 AMWin-MusicPresence.exe。請勿改檔名或放入共用可寫目錄。

Windows x64、.NET 10 SDK、PowerShell 7 執行 ./BuildReleases.ps1，輸出在 artifacts/v版本號。過渡版以 -Bridge 建置，限原 K1 持有者簽署。新版以 -Sign -KeyTool 指定另行保管的本機簽署工具。兩者均簽署 UTF-8 的版本標籤、換行 LF、完整執行檔的 SHA256 大寫十六進位值。請勿提交私鑰。自行分支需替換公鑰及更新網址，金鑰遺失須重新手動部署信任新公鑰的版本。

診斷參數 --mode-test 回傳 0 表示平衡模式、30 表示嚴格模式。--test 檢查比對、優先序和版本，--ui-test 載入設定介面，--probe 只讀播放資訊。--probe 回傳 0 代表有歌曲網址及進度，1 缺網址，2 缺進度，3 兩者都缺，10 未匹配，13 發生例外。--verify v主版.次版.修訂 用旁邊的 .exe.sig 自我檢查，不能取代首次安裝前的獨立雜湊比對。

2026-12-27 由 kkbox2a 從 [AMWin-RP v1.6.3](README-UPSTREAM.md) 修改。修改項目包括 YouTube Music 辨識、Discord 來源切換、獨立設定與捷徑、發行建置及簽章更新。保留上游授權與歷史，其他語言的原始文件僅描述上游版本。
