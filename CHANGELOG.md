# 版本紀錄

[目前版本與下載](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/latest) · [歷史版本與過渡版](https://github.com/kkbox2a/AMWin-MusicPresence/releases)

**首次安裝**請依照[安裝說明](README.md)下載同一版本的 EXE、`.sig` 與 `.sha256`。歷史發布頁保留當時的說明，舊版 EXE 僅保留 OTA 所需的 v1.11.5。

**舊版升級**時，早於 v1.11.5 的程式會先取得原倉庫的過渡版。重新啟動後，程式會從新發行倉庫選取符合版本格式的最高可用更新，包含符合格式的預發行版，無須逐版安裝。

以下按版本號由新到舊排列，日期採 GitHub 發布時間（UTC）。各版的設定與限制記錄當時的行為，現行操作請參閱 [README](README.md)。

## 1.12.5 Apple Music 桌面版換曲更新

2027-01-02 · 正式版 · [v1.12.5 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.5)

- 收到 Windows 換曲通知後提早查詢歌曲資訊，核對播放器中的歌名、演出者和專輯，降低同曲不同版本連錯專輯的機會。
- 在記憶體暫存已確認的專輯曲目，讓同專輯換曲更快附上聆聽按鈕。遇到 Windows 暫時回報上一首進度時，忽略不相符的時間資料。
- 新狀態進入 Discord 傳送佇列時立即通知傳送執行緒，減少重複送出相同活動。好友端顯示時間仍受網路及 Discord 同步影響，部分換曲可能超過 3 秒。
- Chrome 擴充功能維持 1.1.13，OTA 來源及驗簽方式不變。

## 1.12.4 YouTube Music 換曲資訊補送

2027-01-01 · 正式版 · [v1.12.4 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.4)

- 修正換曲時影片連結、專輯或藝人資料分批到達，導致 Discord 可能缺少封面、專輯及聆聽按鈕的問題。
- 使用目前已核對的影片連結與最新活動資料，最多補送兩次。切換影片或清除活動會取消舊排程。Chrome 擴充功能維持 1.1.13，OTA 來源及簽章驗證不變。

## 1.12.3 更新後的啟動保護

2027-01-01 · 正式版 · [v1.12.3 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.3)

- 從本版發起 OTA 時，舊程序會在釋放桌面單例後觀察新版 12 秒。若新版在期間內以非零狀態退出，會核對安裝檔、備份版本及簽章，符合條件時自動還原並啟動上一版。
- 記錄啟動失敗的版本，暫停自動重試該版與更早版本。更高版本仍可照常更新，也可按「立即檢查更新」並確認重試。
- 建置流程加入獨立的跨程序回歸測試，涵蓋異常退出、正常退出、備份損壞及重試限制。

## 1.12.2 自動更新與校驗檔

2027-01-01 · 正式版 · [v1.12.2 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.2)

- 在設定中重新開啟自動檢查後，約 15 秒後開始檢查，之後每 12 小時一次。關閉時取消排程，不影響「立即檢查更新」。
- 新版啟動時，若已有標準格式的 `.sha256`，且摘要與本機簽章不符，會核驗 EXE 與簽章再更新校驗檔。未提供校驗檔時不會自行建立。
- 更新請求的 User-Agent 改用實際執行版本。同步更新九種語系的檢查、安裝及錯誤訊息。

## 1.12.1 長時間播放時的 CPU 負載

2026-12-31 · 正式版 · [v1.12.1 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.1)

- 修正啟用 YouTube Music 偵測後，長時間播放 Apple Music 時 AMWin 和 Windows 媒體服務的 CPU 用量持續上升的問題。
- 共用 Windows 媒體管理器，每次偵測仍重新讀取播放來源。保留兩個播放器之間的自動切換，Chrome 擴充功能維持 1.1.13，無須重新安裝。
- 發布前以掌機候選版連續實播 3 小時，並透過第二個 Discord 帳號確認兩個播放來源可來回切換。

## 1.12.0 新發行倉庫首版

2026-12-30 · 正式版 · [v1.12.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence-Releases/releases/tag/v1.12.0)

- 改善 YouTube Music 快速換曲時的封面與聆聽連結配對、Apple Music 背景播放進度，以及更新後重新啟動的流程。內含 Chrome 擴充功能 1.1.13。
- 從本版起，主程式與後續更新均由新發行倉庫提供，使用新金鑰（K2）簽章。

## 1.11.5 舊版使用者的 OTA 過渡版

2026-12-30 · 過渡版 · [v1.11.5 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.5)

- 本版由原倉庫提供，沿用原金鑰（K1）簽章，讓舊版可以驗證並安裝。重新啟動後，程式會依原有設定從新發行倉庫檢查更新，並用 K2 公鑰驗證後續版本。
- 請保留檔名與設定。若已關閉自動更新，請手動檢查更新。早期版本若未自動結束，請正常退出後重新開啟。
- 本版與 v1.12.0 使用[同一份原始碼](https://github.com/kkbox2a/AMWin-MusicPresence/commit/e5134837ac3b9336ee2c4e2c5554bb548d56801a)，兩者的建置設定與簽章不同。

## 1.11.3 舊版升級後自動顯示歌名

2026-12-27 · Beta · [v1.11.3 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.3)

- 首次執行會將 Discord 單行狀態設為歌曲名稱，包含舊設定檔指定演出者或平台的安裝。之後手動選擇的內容會保留。
- 適用 Apple Music 與 YouTube Music。Chrome 擴充功能維持 1.1.5，無須重新載入。

## 1.11.2 YouTube Music 播放辨識與 Discord 歌名

2026-12-27 · Beta · [v1.11.2 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.2)

- 首頁、前景與背景優先核對擴充功能和 Windows 播放資料，缺少分頁歌名時也可同步。支援播放器額外附上的合作演出標註。
- 擴充功能 1.1.5 在收合時保留同曲已核對的影片 ID。缺少 ID 時向同一份 YouTube Music 文件的播放器核對目前歌曲和影片 ID。尚未取得時會在短時間內重試三次。
- Discord 單行狀態預設顯示歌曲名稱，保留已儲存的選擇。

## 1.11.1 Chrome 安裝精靈

2026-12-27 · Beta · [v1.11.1 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.1)

啟用 YouTube Music 且尚未設定本機連線時，首次啟動會顯示精靈。可選擇稍後再說，或按「開始設定」核驗簽章、自動開啟 Chrome 擴充功能頁及資料夾。依畫面提示手動開啟開發人員模式、載入未封裝項目。若 Chrome 忽略內部網址，精靈會在新開的繁中或英文 Chrome 視窗，透過 Windows UI 自動化在空白且聚焦的網址列輸入固定網址。若 Chrome 不在標準路徑或自動導覽失敗，請手動輸入 chrome://extensions/。

精靈只接受開始設定後收到的內建版本回報。新安裝無須播放歌曲。若已安裝，可按擴充功能卡片的重新載入。等候 30 秒後會顯示排查提示，並繼續偵測。這項檢查確認本機連線，無法辨別同一 Windows 使用者的多個 Chrome 設定檔，也不檢查 Discord 狀態。關閉精靈會保留已套用的設定。

Chrome 擴充功能維持 1.1.0。

## 1.11.0 Chrome 擴充功能隨主程式更新

2026-12-27 · Beta · [v1.11.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.11.0)

內含 AMWin · YouTube Music 1.1.0。「一般」可開關自動同步、檢查版本或修復。已註冊同一路徑的電腦預設開啟同步。主程式啟動時核驗 EXE 的 RSA-PSS 簽章，舊版 OTA 缺少簽章檔時會從 GitHub 補抓。簽章驗證失敗時不會更新擴充功能。只替換內建檔案，保留上一份 Extension.previous，替換失敗時嘗試還原。若檔案已修改、版本較新或資料夾有其他檔案，可能需先自行檢查。修復會用內建版覆蓋檔案。

擴充功能透過現有本機連線回報版本。啟動 Chrome、播放回報或已開啟的 YouTube Music 頁面閒置檢查（約兩分鐘，背景可能延後）時，舊版可收到重新載入要求。主程式五分鐘內最多要求一次。載入新版後會重新連接已開啟的 YouTube Music 分頁與 PWA。Chrome 停用擴充功能、權限變動或載入錯誤時可能需要手動處理。版本回報只代表最後一次通訊。

從擴充功能 1.0.0 或 1.0.1 升級時，檔案同步完成後，需在 Chrome 擴充功能頁手動重新載入一次。

## 1.10.1 雙語歌名

2026-12-27 · Beta · [v1.10.1 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.10.1)

內含擴充功能 1.0.1，修正播放器顯示「本地歌名 - 原名」而 Windows 只提供原名時漏掉封面與連結的情況。

當時已安裝 1.0.0 的使用者需在一般設定重新解出擴充功能檔案，再到 Chrome 按「重新載入」。

## 1.10.0 YouTube Music 原始封面與聆聽按鈕

2026-12-27 · Beta · [v1.10.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.10.0)

選配的 Chrome 擴充功能支援一般分頁和 Chrome 安裝的 PWA。先播放並確認同步，再切到背景或最小化。取得影片 ID 時，其他人可以在你的 Discord 個人資料按「在 YouTube Music 聆聽」前往同一個版本。封面使用 i.ytimg.com 的 hqdefault.jpg，可能有黑邊。若播放器只回傳專輯圖又沒有可辨識的影片 ID，可能只顯示平台圖示。

內含擴充功能 1.0.0，僅在 `music.youtube.com` 執行，透過 Chrome Native Messaging 將曲名、影片 ID 與文件識別碼傳至本機。啟用連線模式後停用第三方縮圖上傳。

## 1.9.3 Chrome 音訊標記修正

2026-12-27 · Beta · [v1.9.3 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.9.3)

Chrome 會在播放標記後附加記憶體用量。辨識分頁時只移除符合繁中或英文格式的 MB 或 GB 數值尾註，仍須核對原有的音訊標記和來源。適用於 YouTube Music 與 Apple Music 網頁版。

## 1.9.2 YouTube Music 最小化切歌

2026-12-27 · Beta · [v1.9.2 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.9.2)

先在 Chrome 或 PWA 播放並確認已同步，再最小化。PWA 在視窗最小化且文件標題未刷新時，核對同一個已驗證的視窗與文件、YouTube Music 網域和唯一的專用媒體來源。超過 15 秒未能核對或重啟程式時，請還原視窗重新驗證。一般分頁繼續核對音訊標記與曲名，平衡模式會避開與分頁曲名不符的舊影片網址。

切歌時若短暫找不到歌曲，先清除 Discord 活動並保留連線約 12 秒。封面處理較慢時可先顯示歌名與進度，再補上新圖。沒有可靠的影片網址時仍須自行啟用縮圖上傳才有自訂封面，第三方託管與 Discord 顯示可能延遲。未新增權限。

## 1.9.1 Chrome 最小化切歌

2026-12-27 · Beta · [v1.9.1 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.9.1)

播放時先選取 Apple Music 網頁版，待辨識完成再最小化。最小化期間只延續同一個已核對、仍有音訊標記的分頁。使用 Windows 的曲目資料和 Apple 曲庫長度估算新曲進度，還原視窗後再依滑桿校正。未開啟封面或查不到曲長時可能沒有進度條。無法核對超過 15 秒後須重新選取播放分頁。背景辨識有誤判風險，不需新增瀏覽器權限。

診斷參數 --apple-transition 會向 Apple 查詢曲目，不連線 Discord。先讓歌曲在前景播放，啟動診斷後最小化，約 48 秒內換歌。0 表示新曲有封面和時間軸，1 缺封面，2 缺時間軸，3 兩者都缺，10 初始分頁未驗證，11 切歌時未最小化，12 逾時。

## 1.9.0 Apple Music 網頁版

2026-12-27 · Beta · [v1.9.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.9.0)

在 Chrome 開啟 [Apple Music](https://music.apple.com/)，播放時先選取該分頁。一般設定的「同步 Apple Music 網頁版」預設開啟。同步時會向 Discord 分享正在聽的歌曲。Apple Music 桌面版播放時優先於網頁版，YouTube Music 的優先選項仍有效。暫停網頁播放會移除網頁活動，依原設定切回其他來源。

* 以 Windows 媒體資料搭配 Chrome 分頁音訊標記、網址、播放器歌名與進度滑桿核對。支援繁中及英文音訊標記。若有多個播放來源或移動分頁，請先暫停其他分頁再選取 Apple Music。背景時只能延續已核對的分頁身分，無法持續核對網址，仍有誤判風險。長時間暫停或重啟後需重新選取。背景切歌的進度為估計，拖曳後請選取分頁校正。
* 開啟封面時以歌名及演出者向 Apple iTunes Search 查詢該地區的專輯、封面和歌曲連結。資料不完整時同名版本可能不同，無匹配時使用圖示。網頁版不使用第三方縮圖上傳、歌詞或聆聽紀錄服務。
* --apple-probe 會執行上述 Apple 查詢，不連線 Discord。回傳 0 代表有封面和時間軸，1 缺封面，2 缺時間軸，3 兩者都缺，10 未匹配。

## 1.8.5 標題比對修正

2026-12-27 · Beta · [v1.8.5 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.5)

Chrome 有時會合併歌名中的連續空白，Windows 則保留原始文字。比對時將連續空白、全形空白及不換行空白統一為一個空格，保留單字間隔及原有來源檢查。

## 1.8.4 平衡模式與 YouTube Music PWA

2026-12-27 · Beta · [v1.8.4 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.4)

「設定 → YouTube Music 辨識模式」提供兩種選擇。升級後預設使用平衡模式，保留原有的縮圖上傳選項。新的安裝預設不會上傳縮圖。

* **平衡模式**每次從所有 Chrome 視窗找出唯一一組歌名、YouTube Music 分頁標題及音訊播放標記吻合的來源。選取中的分頁另檢查 HTTPS 網址。背景分頁不需事先選取，重啟或長時間暫停後可重新比對。找不到唯一對應時暫停同步。無法直接驗證背景網址，惡意網站可能仿冒分頁名稱及媒體資訊。介意此風險可選嚴格模式或關閉縮圖上傳。
* **嚴格模式**先選取播放分頁確認 HTTPS 網域，切回背景後只接受同一個分頁。超過 15 秒無法確認或更換視窗後請重新選取。驗證失敗時不發布活動。
* **Chrome 安裝的 YouTube Music PWA** 使用獨立 Windows 媒體來源，核對應用識別碼、YouTube Music 視窗、文件網域與歌名。和普通分頁同時播放時優先採用 PWA，兩者都遵守 Apple Music 桌面版的優先順序設定。已驗證環境為 Windows 11、Chrome 159 預設設定檔。其他瀏覽器及不同設定檔可能使用不同識別碼。

## 1.8.3 背景切歌

2026-12-27 · Beta · [v1.8.3 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.3)

播放時先選取一次 YouTube Music 分頁，讓程式確認 HTTPS 網域，再切到其他分頁。切歌時，即使 Windows 媒體資訊和 Chrome 標題短暫不同步，仍會保留原分頁識別碼最多 15 秒。重新比對到同一程序、視窗、分頁、播放標記與歌名後，才可處理新封面。支援「原文 - 譯名」標題與 Windows 只回報譯名的情況。

* 驗證只存在記憶體。重新啟動程式、移動分頁、超過 15 秒無法核對或同時有多個 Chrome 播放工作階段後，請重新選取播放分頁。背景分頁無法直接核對目前網址，分頁識別碼及播放標記不能完全排除網頁偽裝。需要更高隱私時可關閉縮圖上傳。
* 唯讀診斷 --tab-test 會在四分鐘內比對兩首不同的已驗證歌曲。回傳 0 表示成功，20 表示未驗證到歌曲，21 表示未驗證到下一首。診斷不連 Discord，也不上傳圖片。

## 1.8.2 封面更新

2026-12-27 · Beta · [v1.8.2 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.2)

修正 Windows 視窗標題略去 & 符號時未能取得封面的問題，縮短播放期間的檢查間隔，相同縮圖只裁切一次。網路和 Discord 快取仍會影響顯示時間。

## 1.8.1 更新修正

2026-12-27 · Beta · [v1.8.1 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.1)

將更新排程及退出流程交由 WPF 介面執行緒處理。從 1.7.0 或 1.8.0 自動更新時，舊程式可能在新版啟動後仍在執行。若出現兩個系統匣圖示，請結束兩個程式，再開啟更新後的檔案一次。修正適用於由 1.8.1 發起的後續更新。

## 1.8.0 新功能

2026-12-27 · Beta · [v1.8.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.8.0)

* 「一般 → 語言」新增繁體中文（台灣），也支援跟隨系統。
* 優先以 YouTube 影片 ID 顯示封面。沒有 ID 時，可在「一般」勾選「無歌曲網址時，上傳 YouTube Music 縮圖」。此功能預設關閉。請先在 Chrome 選取播放中的 YouTube Music 分頁，確認網址後才會允許該分頁上傳。切到背景時需能辨識相同的分頁與音訊播放標記。重新開啟、暫停或切換來源後可能需要重新選取分頁。Windows 提供的低解析度縮圖可能較模糊。
* 開啟後只在 YouTube Music 為選定來源、啟用 Discord 與封面、Chrome 只有一個播放工作階段時，才可能上傳。只把 Windows 播放縮圖置中裁切、重新編碼成 256 × 256 PNG，不附歌名或帳號。使用 [tmpfiles.org](https://tmpfiles.org/api) 公開託管，要求保存一小時，服務看得到連線 IP，取得網址的人可查看圖片。第三方及 Discord 快取可能留存更久，取消勾選不會刪除已傳出的圖片。
* 網址只在記憶體快取，程式會核對回傳圖片的位元組並更新短效連結。無法驗證時改用平台圖示。上傳不需金鑰，不讀 Chrome 密碼或 Cookie。請只分享有權公開的圖片。診斷參數 --cover-test 會上傳公開的程式圖示，--art-probe 會依上傳設定測試真實縮圖，--probe 不會上傳。

## 1.7.0 首次公開測試

2026-12-27 · Beta · [v1.7.0 發布說明](https://github.com/kkbox2a/AMWin-MusicPresence/releases/tag/v1.7.0)

- 支援 Windows 11 24H2 以上的 x64 系統，可將 Microsoft Store 版 Apple Music 或 Chrome 一般分頁中的 YouTube Music 播放狀態同步到 Discord。沒有歌曲網址時使用預設圖示。
- 可從系統匣設定播放來源與更新方式。更新包含測試版，預設先詢問，也可選擇自動安裝。更新檔附 RSA-PSS 簽章，EXE 未附 Windows Authenticode 簽章。
- 當時已測試本機歌曲偵測、設定載入、簽章與模擬替換，尚未驗證 Discord 實際卡片及跨版本線上更新。

---

<details>
<summary>開發紀錄 · 1.11.4 候選版（未發布）</summary>

以下保留開發期間的原始碼變更紀錄。此候選版沒有獨立的 GitHub Release 或標籤，不屬於 OTA 升級步驟。

- YouTube Music 短時間內超過 32 份文件回報時，仍會排除尚未過期的同名歧義，避免取用其他分頁的歌曲連結。
- Chrome 安裝精靈在較矮的工作區會捲動說明與路徑，保留底部操作按鈕。切換步驟會回到頁首，同一步驟再次檢查時保留捲動位置。
- Apple Music 網頁播放器回報無效位置或歌曲已結束時，停止顯示舊進度。有效位置恢復後再校正時間。
- Apple Music 網頁播放中斷後，背景恢復到其他歌曲時不再推測從零秒開始，待播放器提供進度後再顯示。
- Apple Music 會略過帶有空白重複曲目參數或多餘查詢起始符號的專輯連結。
- Chrome 橋接 1.1.11 在先取得影片編號、稍後才收到歌手或專輯時，會補記身分資料，避免同名換曲沿用舊連結。
- Chrome 橋接 1.1.10 保留同一影片暫時缺少的歌手或專輯資料，以便排除同名換曲的舊連結。桌面與擴充均略過重複的影片編號參數，桌面可辨識播放清單參數在前的網址。
- Apple Music 搜尋結果提供專輯編號時，也會核對專輯網址，避免歌曲編號相同卻連到其他版本。
- Apple Music 網頁會核對歌曲及專輯連結的編號，缺少必要編號或與搜尋結果的曲目編號不符時隱藏連結。
- 多個 Chrome 設定檔交替回報時，只在最新回報與內建版本一致時顯示已同步。
- 同一 Windows 使用者與工作階段重複開啟程式時，沿用原本的常駐程序及設定視窗。切換語言或更新後的重啟會等待舊程序結束。
- 正常結束時，Discord 連線仍可用就先送清除活動，再關閉連線。
- Discord 晚開或重新連線時只同步最後一次要求的歌曲或清除狀態，避免依序顯示斷線期間的舊歌。
- Chrome 橋接 1.1.9 在暫停後清除舊歌失敗時最多重試三次，每次先核對播放狀態，恢復播放後不再補送舊的清除要求。
- Chrome 橋接 1.1.8 在回報完成後補讀最新一首，避免快速換曲、分頁返回或持續更新頁面時漏報。播放器查得的影片 ID 也會用來排除同名換歌後的舊連結。
- Apple Music 網頁遇到同名多版本會略過無法確認的封面與按鈕。保留聆聽連結中的歌曲編號。慢速查詢先顯示曲名，再補上同一版本的資料。
- YouTube Music 遇到超出可表示範圍的時間，保留歌曲資訊並略過進度。
- 新增離線安裝精靈等待頁診斷與延遲回報回歸測試。
- Chrome 橋接 1.1.7 在標題先變更、網址或圖片尚未更新時排除舊曲 ID，涵蓋現場版與混音版切換。
- 網頁換曲時若暫時讀不到播放資訊，改為每 180 毫秒重查，最長等待 2.2 秒再清除 Discord 活動。停用同步仍直接清除。
- Chrome 在最小化或換曲時重建介面，若讀取的元素已失效，會重新核對一次播放來源及分頁。
- 修正 Discord 回報缺少圖片欄位時的合併例外，使用上游 Discord RPC v1.6.2 原始碼。
- 修正 Apple Music 暫停時啟動誤報正在播放，避免舊歌曲查詢覆蓋新曲，並依本機日期切換日誌。
- YouTube Music 切歌後取得連結時，限次重送 Discord 活動。Chrome 橋接 1.1.6 避免同名歌曲沿用舊網址，並取消頁面離開前仍在查詢的結果。
- 長文字依完整字素截斷，改善 Apple Music 迷你播放器的短字串、專輯及時間解析。
- 更新安裝失敗時一併還原主程式與原簽章。新增掌機唯讀取樣工具及離線回歸測試。

</details>
