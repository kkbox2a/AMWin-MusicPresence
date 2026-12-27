# AMWin-MusicPresence

在 Discord 桌面版顯示 Apple Music（Microsoft Store 或 Chrome 網頁版）與 YouTube Music（Google Chrome）播放狀態。Windows 11 24H2 或更新版本，x64 測試版。

[下載測試版](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.0) · [原作者 PKBeam / AMWin-RP](https://github.com/PKBeam/AMWin-RP/tree/v1.6.3) · [GPL-3.0](LICENSE)

## 1.11.0 Chrome 擴充功能隨主程式更新

內含 AMWin · YouTube Music 1.1.0。「一般」可開關自動同步、檢查版本或修復。已註冊同一路徑的電腦預設開啟同步。主程式啟動時核驗 EXE 的 RSA-PSS 簽章，舊版 OTA 缺少簽章檔時會從 GitHub 補抓。簽章驗證失敗時不會更新擴充功能。只替換內建檔案，保留上一份 Extension.previous，替換失敗時嘗試還原。若檔案已修改、版本較新或資料夾有其他檔案，可能需先自行檢查。修復會用內建版覆蓋檔案。

擴充功能透過現有本機連線回報版本。啟動 Chrome、播放回報或已開啟的 YouTube Music 頁面閒置檢查（約兩分鐘，背景可能延後）時，舊版可收到重新載入要求。主程式五分鐘內最多要求一次。載入新版後會重新連接已開啟的 YouTube Music 分頁與 PWA。Chrome 停用擴充功能、權限變動或載入錯誤時可能需要手動處理。版本回報只代表最後一次通訊。

## 1.10.1 雙語歌名

內含擴充功能 1.0.1，修正播放器顯示「本地歌名 - 原名」而 Windows 只提供原名時漏掉封面與連結的情況。

## 1.10.0 YouTube Music 原始封面與聆聽按鈕

選配的 Chrome 擴充功能支援一般分頁和 Chrome 安裝的 PWA。先播放並確認同步，再切到背景或最小化。取得影片 ID 時，其他人可以在你的 Discord 個人資料按「在 YouTube Music 聆聽」前往同一個版本。封面使用 i.ytimg.com 的 hqdefault.jpg，可能有黑邊。若播放器只回傳專輯圖又沒有可辨識的影片 ID，可能只顯示平台圖示。

### 每台電腦首次設定

1. 透過 OTA 或下載已核對的 EXE，放在固定的個人資料夾。在一般設定按「設定或修復並開啟資料夾」。程式會從 EXE 內解出擴充功能，將目前使用者的 Chrome 原生訊息主機註冊到這份 EXE。移動 EXE 後請重新按一次。
2. 在播放音樂的 Chrome 設定檔打開 chrome://extensions，開啟開發人員模式，選「載入未封裝項目」，選擇上一步的資料夾（%LOCALAPPDATA%\AMWin-MusicPresence\ChromeBridge\Extension）。確認名稱為 AMWin · YouTube Music，ID 為 fjeflhdjdhmknjicppmjmgangidfioag。
3. 已經載入 1.0.0 或 1.0.1 的設定檔請在桌面更新完成、檔案已同步後到 chrome://extensions 按一次重新載入。確認顯示 1.1.0，以後同權限的升級可自動重新載入。
4. 若要停用，先在 Chrome 停用或移除，再關閉桌面程式並執行 AMWin-MusicPresence.exe --remove-bridge，重開程式。此時舊的第三方縮圖上傳偏好會重新生效，如不需要請先取消勾選。

### 資料流

擴充功能僅注入 https://music.youtube.com/，比對播放列和 Media Session，傳遞歌名、影片 ID 及文件識別碼。透過 Chrome Native Messaging 短暫啟動同一份 EXE，在同一使用者的 Windows 具名管道傳送，不開 TCP 連接埠。桌面程式仍會核對 Windows 播放來源和歌名，並只從格式合格的影片 ID 組成固定網域的封面和連結。啟用原生連線後即使原先勾選上傳，也不使用 tmpfiles.org。Discord 仍會取得顯示的曲目、連結和封面。擴充功能運作獨立於桌面開關，若不想讓它讀取歌名請在 Chrome 停用。請避免同時播放同名的不同版本，關閉分頁時殘留的配對可能保留最多 150 秒。

## 1.9.3 Chrome 音訊標記修正

Chrome 會在播放標記後附加記憶體用量。辨識分頁時只移除符合繁中或英文格式的 MB 或 GB 數值尾註，仍須核對原有的音訊標記和來源。適用於 YouTube Music 與 Apple Music 網頁版。

## 1.9.2 YouTube Music 最小化切歌

先在 Chrome 或 PWA 播放並確認已同步，再最小化。PWA 在視窗最小化且文件標題未刷新時，核對同一個已驗證的視窗與文件、YouTube Music 網域和唯一的專用媒體來源。超過 15 秒未能核對或重啟程式時，請還原視窗重新驗證。一般分頁繼續核對音訊標記與曲名，平衡模式會避開與分頁曲名不符的舊影片網址。

切歌時若短暫找不到歌曲，先清除 Discord 活動並保留連線約 12 秒。封面處理較慢時可先顯示歌名與進度，再補上新圖。沒有可靠的影片網址時仍須自行啟用縮圖上傳才有自訂封面，第三方託管與 Discord 顯示可能延遲。未新增權限。

## 1.9.1 Chrome 最小化切歌

播放時先選取 Apple Music 網頁版，待辨識完成再最小化。最小化期間只延續同一個已核對、仍有音訊標記的分頁。使用 Windows 的曲目資料和 Apple 曲庫長度估算新曲進度，還原視窗後再依滑桿校正。未開啟封面或查不到曲長時可能沒有進度條。無法核對超過 15 秒後須重新選取播放分頁。背景辨識有誤判風險，不需新增瀏覽器權限。

診斷參數 --apple-transition 會向 Apple 查詢曲目，不連線 Discord。先讓歌曲在前景播放，啟動診斷後最小化，約 48 秒內換歌。0 表示新曲有封面和時間軸，1 缺封面，2 缺時間軸，3 兩者都缺，10 初始分頁未驗證，11 切歌時未最小化，12 逾時。

## 1.9.0 Apple Music 網頁版

在 Chrome 開啟 [Apple Music](https://music.apple.com/)，播放時先選取該分頁。一般設定的「同步 Apple Music 網頁版」預設開啟。同步時會向 Discord 分享正在聽的歌曲。Apple Music 桌面版播放時優先於網頁版，YouTube Music 的優先選項仍有效。暫停網頁播放會移除網頁活動，依原設定切回其他來源。

* 以 Windows 媒體資料搭配 Chrome 分頁音訊標記、網址、播放器歌名與進度滑桿核對。支援繁中及英文音訊標記。若有多個播放來源或移動分頁，請先暫停其他分頁再選取 Apple Music。背景時只能延續已核對的分頁身分，無法持續核對網址，仍有誤判風險。長時間暫停或重啟後需重新選取。背景切歌的進度為估計，拖曳後請選取分頁校正。
* 開啟封面時以歌名及演出者向 Apple iTunes Search 查詢該地區的專輯、封面和歌曲連結。資料不完整時同名版本可能不同，無匹配時使用圖示。網頁版不使用第三方縮圖上傳、歌詞或聆聽紀錄服務。
* --apple-probe 會執行上述 Apple 查詢，不連線 Discord。回傳 0 代表有封面和時間軸，1 缺封面，2 缺時間軸，3 兩者都缺，10 未匹配。

## 1.8.5 標題比對修正

Chrome 有時會合併歌名中的連續空白，Windows 則保留原始文字。比對時將連續空白、全形空白及不換行空白統一為一個空格，保留單字間隔及原有來源檢查。

## 1.8.4 平衡模式與 YouTube Music PWA

「設定 → YouTube Music 辨識模式」提供兩種選擇。升級後預設使用平衡模式，保留原有的縮圖上傳選項。新的安裝預設不會上傳縮圖。

* **平衡模式**每次從所有 Chrome 視窗找出唯一一組歌名、YouTube Music 分頁標題及音訊播放標記吻合的來源。選取中的分頁另檢查 HTTPS 網址。背景分頁不需事先選取，重啟或長時間暫停後可重新比對。找不到唯一對應時暫停同步。無法直接驗證背景網址，惡意網站可能仿冒分頁名稱及媒體資訊。介意此風險可選嚴格模式或關閉縮圖上傳。
* **嚴格模式**先選取播放分頁確認 HTTPS 網域，切回背景後只接受同一個分頁。超過 15 秒無法確認或更換視窗後請重新選取。驗證失敗時不發布活動。
* **Chrome 安裝的 YouTube Music PWA** 使用獨立 Windows 媒體來源，核對應用識別碼、YouTube Music 視窗、文件網域與歌名。和普通分頁同時播放時優先採用 PWA，兩者都遵守 Apple Music 桌面版的優先順序設定。已驗證環境為 Windows 11、Chrome 159 預設設定檔。其他瀏覽器及不同設定檔可能使用不同識別碼。

以下是歷史版本的行為，辨識規則以 1.8.4 為準。

## 1.8.3 背景切歌

播放時先選取一次 YouTube Music 分頁，讓程式確認 HTTPS 網域，再切到其他分頁。切歌時，即使 Windows 媒體資訊和 Chrome 標題短暫不同步，仍會保留原分頁識別碼最多 15 秒。重新比對到同一程序、視窗、分頁、播放標記與歌名後，才可處理新封面。支援「原文 - 譯名」標題與 Windows 只回報譯名的情況。

* 驗證只存在記憶體。重新啟動程式、移動分頁、超過 15 秒無法核對或同時有多個 Chrome 播放工作階段後，請重新選取播放分頁。背景分頁無法直接核對目前網址，分頁識別碼及播放標記不能完全排除網頁偽裝。需要更高隱私時可關閉縮圖上傳。
* 唯讀診斷 --tab-test 會在四分鐘內比對兩首不同的已驗證歌曲。回傳 0 表示成功，20 表示未驗證到歌曲，21 表示未驗證到下一首。診斷不連 Discord，也不上傳圖片。

## 1.8.2 封面更新

修正 Windows 視窗標題略去 & 符號時未能取得封面的問題，縮短播放期間的檢查間隔，相同縮圖只裁切一次。網路和 Discord 快取仍會影響顯示時間。

## 1.8.1 更新修正

將更新排程及退出流程交由 WPF 介面執行緒處理。從 1.7.0 或 1.8.0 自動更新時，舊程式可能在新版啟動後仍在執行。若出現兩個系統匣圖示，請結束兩個程式，再開啟更新後的檔案一次。修正適用於由 1.8.1 發起的後續更新。

## 1.8.0 新功能

* 「一般 → 語言」新增繁體中文（台灣），也支援跟隨系統。
* 優先以 YouTube 影片 ID 顯示封面。沒有 ID 時，可在「一般」勾選「無歌曲網址時，上傳 YouTube Music 縮圖」。此功能預設關閉。請先在 Chrome 選取播放中的 YouTube Music 分頁，確認網址後才會允許該分頁上傳。切到背景時需能辨識相同的分頁與音訊播放標記。重新開啟、暫停或切換來源後可能需要重新選取分頁。Windows 提供的低解析度縮圖可能較模糊。
* 開啟後只在 YouTube Music 為選定來源、啟用 Discord 與封面、Chrome 只有一個播放工作階段時，才可能上傳。只把 Windows 播放縮圖置中裁切、重新編碼成 256 × 256 PNG，不附歌名或帳號。使用 [tmpfiles.org](https://tmpfiles.org/api) 公開託管，要求保存一小時，服務看得到連線 IP，取得網址的人可查看圖片。第三方及 Discord 快取可能留存更久，取消勾選不會刪除已傳出的圖片。
* 網址只在記憶體快取，程式會核對回傳圖片的位元組並更新短效連結。無法驗證時改用平台圖示。上傳不需金鑰，不讀 Chrome 密碼或 Cookie。請只分享有權公開的圖片。診斷參數 --cover-test 會上傳公開的程式圖示，--art-probe 會依上傳設定測試真實縮圖，--probe 不會上傳。

## 第一次使用

1. 結束舊版 AMWin-RP，停用 PreMiD 的 YouTube Music 活動，避免重複。Discord 桌面版需允許分享活動。
2. 將 AMWin-MusicPresence.exe 放在個人可寫入的固定資料夾，不用系統管理員權限。首次下載用 PowerShell 的 Get-FileHash 核對 SHA256。沒有 Windows Authenticode 簽章。
3. 啟動後雙擊系統匣圖示。預設開啟兩種來源，同時播放時優先 Apple Music，可勾選「同時播放時優先顯示 YouTube Music」。暫停 YouTube Music 或失去匹配後，回到 Apple Music 或清除本程式的活動。可在設定中開啟隨 Windows 啟動。
4. 希望各台自動更新，請保留啟動檢查並勾選「自動安裝已簽章的更新並重啟」。每台首次安裝一次，設定各自獨立。未勾選時會先詢問。也能手動按「立即檢查更新」。

## 來源與隱私

* Apple Music 沿用上游每 5 秒以 FlaUI 讀取桌面介面，透過 music.apple.com 查封面和連結。歌詞、Last.fm 與 ListenBrainz 沿用上游設定，僅適用於 Apple Music 桌面版。上游本機日誌可能包含歌曲資訊。
* YouTube Music 播放時約每 0.8 秒透過 Windows 媒體工作階段找播放中的 Chrome，並以 UI Automation 比對歌曲與視窗或分頁名稱。前景分頁比對文件網址，背景分頁採用播放音訊標記。只在能解析標準 watch?v= 網址時附歌曲連結與 i.ytimg.com 縮圖，其他情況若未取得縮圖則顯示 [Icons8](https://icons8.com/) 圖示。網址只保留影片 ID。
* Chrome 可能合併多個播放來源，背景名稱、語系、同名歌曲或網站偽造的標題可能造成漏判或誤判。若有隱私疑慮請取消同步。可使用 Chrome 分頁或從 Chrome 安裝的 YouTube Music PWA。
* 兩個來源各自使用公開的 Discord Application ID，透過本機 Discord IPC 發出 Listening 活動。不需要 Discord 密碼、Token、瀏覽器擴充或遠端中繼伺服器。無法控制 Discord 對遊戲活動的排序。

## 更新與建置

啟動 15 秒後及每 12 小時檢查此倉庫 GitHub Releases，包含預發行版，讀取 v主版.次版.修訂 格式的較新版本。更新時核對內嵌公鑰、RSA-PSS/SHA-256 簽章與執行檔版本。保留上一版為 .exe.previous。若新版無法正常開啟，關閉程式並將新版移開，將備份改回 AMWin-MusicPresence.exe。請勿改檔名或放入共用可寫目錄。

Windows x64、.NET 10 SDK、PowerShell 7 執行 ./BuildReleases.ps1，輸出在 artifacts/v版本號。發行者使用 -Sign 與本機 Windows CNG 金鑰簽署 UTF-8 的版本標籤、換行 LF、完整執行檔的 SHA256 大寫十六進位值。請勿提交私鑰。自行分支需替換公鑰及更新網址，金鑰遺失須重新手動部署信任新公鑰的版本。

診斷參數 --mode-test 回傳 0 表示平衡模式、30 表示嚴格模式。--test 檢查比對、優先序和版本，--ui-test 載入設定介面，--probe 只讀播放資訊。--probe 回傳 0 代表有歌曲網址及進度，1 缺網址，2 缺進度，3 兩者都缺，10 未匹配，13 發生例外。--verify v1.10.1 用旁邊的 .exe.sig 自我檢查，不能取代首次安裝前的獨立雜湊比對。

2026-12-27 由 kkbox2a 從 [AMWin-RP v1.6.3](README-UPSTREAM.md) 修改。修改項目包括 YouTube Music 辨識、Discord 來源切換、獨立設定與捷徑、發行建置及簽章更新。保留上游授權與歷史，其他語言的原始文件僅描述上游版本。
