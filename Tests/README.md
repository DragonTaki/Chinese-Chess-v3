# 測試

五個 `net9.0` xUnit 專案已加入主方案，使用正式專案參考，不開啟視窗。請在遊戲 repository 根目錄執行；macOS 執行 .NET 時加上 `DOTNET_ROLL_FORWARD=Major`。

快速測試（排除長時間 AI 與伺服器測試）：

```sh
DOTNET_ROLL_FORWARD=Major dotnet test Chinese-Chess-v3.sln -p:EnableWindowsTargeting=true --filter "Category!=Slow&Category!=Server"
```

所有不需外部伺服器的測試（包含 AI 長測試）：

```sh
DOTNET_ROLL_FORWARD=Major dotnet test Chinese-Chess-v3.sln -p:EnableWindowsTargeting=true --filter "Category!=Server"
```

單一 suite，例如舊工具的 `only Settings`：

```sh
DOTNET_ROLL_FORWARD=Major dotnet test Tests/ChineseChess.Tests.Core/ChineseChess.Tests.Core.csproj --filter "FullyQualifiedName=ChineseChess.Tests.Core.SettingsSuite.Checks"
```

分類：

| Category | 範圍 |
| --- | --- |
| Fast | Core 除 Ai 外的 suite、組裝檢查、LAN |
| Slow | Ai 全套，包含強度校準、交叉對局與預設對局 |
| Server | NetClient 網路與線上 session、ServerE2E 協定 |

LAN 測試會使用本機 TCP 與 UDP 廣播，需要允許本機網路與廣播。各專案停用測試平行執行，因為原檢查共用靜態狀態與語言設定。失敗斷言包含原檢查輸出與例外，保留所有已執行的失敗名稱。

完整測試分三步執行，讓網路測試使用腳本建立的暫存資料庫及 TLS 憑證：

```sh
DOTNET_ROLL_FORWARD=Major dotnet test Chinese-Chess-v3.sln -p:EnableWindowsTargeting=true --filter "Category!=Server"
DOTNET_ROLL_FORWARD=Major bash Tests/ChineseChess.Tests.NetClient/run.sh
DOTNET_ROLL_FORWARD=Major dotnet test Tests/ChineseChess.Tests.ServerE2E/ChineseChess.Tests.ServerE2E.csproj
```

兩個伺服器腳本需要同層的 `Chinese-Chess-v3-Server/`，以及 `ai-agent-taki/custom_tools/chinese-chess-server-dev-cert/make-dev-cert.sh`（非測試憑證工具仍留原處）。需要 Go、.NET、OpenSSL；ServerE2E 另需 Python 3。腳本建置伺服器與 rules host，在暫存目錄使用測試資料庫副本，結束後停止伺服器並清理。NetClient 使用 18180，ServerE2E 使用 18080，不修改追蹤中的資料庫。

NetClient 腳本接受 `dotnet test` 參數，例如只執行線上 session：

```sh
DOTNET_ROLL_FORWARD=Major bash Tests/ChineseChess.Tests.NetClient/run.sh --filter "FullyQualifiedName~SessionSuite"
```

若要直接對已運行的測試伺服器執行 NetClient，先設定 `CHESS_SERVER_HOST`、`CHESS_SERVER_PORT`、`CHESS_SERVER_CERT_SHA256`。測試帳號沿用 `E2E_USER1`／`E2E_PASS1` 至 `E2E_USER4`／`E2E_PASS4`，預設為 `1@test.com`／`1` 至 `4@test.com`／`4`。macOS TLS 開關由測試專案的 runtimeconfig 提供，請不要設定 `DOTNET_SYSTEM_NET_SECURITY_USENETWORKFRAMEWORK`。

```sh
DOTNET_ROLL_FORWARD=Major dotnet test Chinese-Chess-v3.sln -p:EnableWindowsTargeting=true
```

上一個命令會執行全部測試，但必須先備妥 NetClient 的伺服器、憑證與端點環境。平常建議使用上述三步流程。

資料檔：Core 的 `Data/settings-default.golden.ini`、`Data/ecco-golden.tsv` 複製至測試輸出目錄；語言、開局與殘局資料及原始碼掃描由輸出目錄向上尋找主方案後讀取 repository 內容，沒有固定使用者路徑。

## 舊工具與測試對應

| 舊工具／suite | 新測試 |
| --- | --- |
| coretest：未命名的兵卒基礎檢查 | `ChineseChess.Tests.Core.BaselineSuite.Checks` |
| coretest：only AiOpeningBook | `ChineseChess.Tests.Core.AiOpeningBookSuite.Checks` |
| coretest：only AiOpponent | `ChineseChess.Tests.Core.AiOpponentSuite.Checks` |
| coretest：only AiSetup | `ChineseChess.Tests.Core.AiSetupSuite.Checks` |
| coretest：only Ai | `ChineseChess.Tests.Core.AiSuite.Checks` |
| coretest：only AuditCore | `ChineseChess.Tests.Core.AuditCoreSuite.Checks` |
| coretest：only Catalog | `ChineseChess.Tests.Core.CatalogSuite.Checks` |
| coretest：only Check | `ChineseChess.Tests.Core.CheckSuite.Checks` |
| coretest：only Checkbox | `ChineseChess.Tests.Core.CheckboxSuite.Checks` |
| coretest：only DarkChess | `ChineseChess.Tests.Core.DarkChessSuite.Checks` |
| coretest：only Debug | `ChineseChess.Tests.Core.DebugSuite.Checks` |
| coretest：only Decision | `ChineseChess.Tests.Core.DecisionSuite.Checks` |
| coretest：only EndgameMate | `ChineseChess.Tests.Core.EndgameMateSuite.Checks` |
| coretest：only Endgame | `ChineseChess.Tests.Core.EndgameSuite.Checks` |
| coretest：only Extra | `ChineseChess.Tests.Core.ExtraSuite.Checks` |
| coretest：only Fix | `ChineseChess.Tests.Core.FixSuite.Checks` |
| coretest：only FrameStyle | `ChineseChess.Tests.Core.FrameStyleSuite.Checks` |
| coretest：only Hanging | `ChineseChess.Tests.Core.HangingSuite.Checks` |
| coretest：only Jieqi | `ChineseChess.Tests.Core.JieqiSuite.Checks` |
| coretest：only Lang | `ChineseChess.Tests.Core.LangSuite.Checks` |
| coretest：only LogLineBackground | `ChineseChess.Tests.Core.LogLineBackgroundSuite.Checks` |
| coretest：only MainMenu | `ChineseChess.Tests.Core.MainMenuSuite.Checks` |
| coretest：only MenuAccent | `ChineseChess.Tests.Core.MenuAccentSuite.Checks` |
| coretest：only MenuSpacing | `ChineseChess.Tests.Core.MenuSpacingSuite.Checks` |
| coretest：only Notation | `ChineseChess.Tests.Core.NotationSuite.Checks` |
| coretest：only OnlineMapping | `ChineseChess.Tests.Core.OnlineMappingSuite.Checks` |
| coretest：only OpeningCatalog | `ChineseChess.Tests.Core.OpeningCatalogSuite.Checks` |
| coretest：only Opening | `ChineseChess.Tests.Core.OpeningSuite.Checks` |
| coretest：only Orientation | `ChineseChess.Tests.Core.OrientationSuite.Checks` |
| coretest：only OwnCaptureSuicide | `ChineseChess.Tests.Core.OwnCaptureSuicideSuite.Checks` |
| coretest：only Palette | `ChineseChess.Tests.Core.PaletteSuite.Checks` |
| coretest：only PreGameSetup | `ChineseChess.Tests.Core.PreGameSetupSuite.Checks` |
| coretest：only RemoteMode | `ChineseChess.Tests.Core.RemoteModeSuite.Checks` |
| coretest：only Resolver | `ChineseChess.Tests.Core.ResolverSuite.Checks` |
| coretest：only Restart | `ChineseChess.Tests.Core.RestartSuite.Checks` |
| coretest：only RulesHost | `ChineseChess.Tests.Core.RulesHostSuite.Checks` |
| coretest：only Save | `ChineseChess.Tests.Core.SaveSuite.Checks` |
| coretest：only ScrollMath | `ChineseChess.Tests.Core.ScrollMathSuite.Checks` |
| coretest：only ScrollRealSim | `ChineseChess.Tests.Core.ScrollRealSimSuite.Checks` |
| coretest：only ScrollWheelSim | `ChineseChess.Tests.Core.ScrollWheelSimSuite.Checks` |
| coretest：only SettingsMenu | `ChineseChess.Tests.Core.SettingsMenuSuite.Checks` |
| coretest：only Settings | `ChineseChess.Tests.Core.SettingsSuite.Checks` |
| coretest：only StyleCatalog | `ChineseChess.Tests.Core.StyleCatalogSuite.Checks` |
| coretest：only Tactical | `ChineseChess.Tests.Core.TacticalSuite.Checks` |
| coretest：only ThreeKingdoms | `ChineseChess.Tests.Core.ThreeKingdomsSuite.Checks` |
| coretest：only Undo | `ChineseChess.Tests.Core.UndoSuite.Checks` |
| coretest：only ViewModel | `ChineseChess.Tests.Core.ViewModelSuite.Checks` |
| coretest：only WheelRouting | `ChineseChess.Tests.Core.WheelRoutingSuite.Checks` |
| coretest：only WidgetMath | `ChineseChess.Tests.Core.WidgetMathSuite.Checks` |
| composition-check：整套（含 MultiplayerPageChecks、LocalGameChecks、GameLayoutChecks） | `ChineseChess.Tests.Composition.CompositionSuite.Checks` |
| netclient-e2e：傳輸與協定 | `ChineseChess.Tests.NetClient.NetworkSuite.Checks` |
| netclient-e2e：SessionChecks | `ChineseChess.Tests.NetClient.SessionSuite.Checks` |
| lan-test：整套 | `ChineseChess.Tests.Lan.LanSuite.Checks` |
| server-e2e：run.sh 與 e2e.py | `ChineseChess.Tests.ServerE2E.ServerProtocolSuite.Checks` |

ServerE2E 原工具沒有 C# 檢查；保留 shell／Python 流程，由 xUnit 包裝並斷言退出碼。Core 的 MateSolver、RetroTool 與 Explore 輔助程式保留供既有檢查使用；原命令列的資料產生／探索入口不是測試，不另新增測試案例。舊工具保留原處，由 Claude 驗證後移除。
