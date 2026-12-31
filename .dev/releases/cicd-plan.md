# 套件與文件發布

GitHub Packages 與 NuGet.org 使用獨立的 workflow。新版本的發布使用同一來源提交，兩個 workflow 各自重用套件 CI 建置及驗證七個套件，並上傳各自驗證通過的成品。NuGet.org 也可對已齊備的版本只執行 feed 驗收。

## 觸發條件

- 以 `main` 為目標的 PR 執行建置、測試、封裝及套件內容檢查。發布 workflow 另以 SDK 8 與 10 驗證套件安裝。
- 新推送的 `v*` tag 會啟動兩個發布 workflow。使用 `v` 加完整三段式版號，可加 SemVer 預發行後綴，例如 `v0.1.0-preview.1`、`v0.1.0-rc.1` 或 `v0.1.0`。NuGet 會從套件識別移除 `+build` metadata，所以發布 tag 省略這個欄位。
- 手動執行套件工作流程時，選擇平台與既有 tag。預設分支與指定 tag 均須包含對應的 workflow。

在工作分支完成審查與必要驗證後，使用 `git merge --ff-only` 整合至 `main`。如推送會觸發網站部署，先完成發布前審查。每個已發布 tag 維持原始指向。

## 套件發布

1. 更新候選版本的使用說明。發布時從 tag 去掉 `v` 得到七包共用版號，starter 的精確套件參考隨封裝更新。一般 PR 與本機建置沿用 `Directory.Build.props` 的預設版號。將交付內容整合並推送至 `main`。完成發布前審查後，為 `main` 上通過審查的提交建立並單獨推送與版號相符的 annotated tag。
2. GitHub Packages 使用 repository 的 `GITHUB_TOKEN`。NuGet.org 先查詢該版七個套件 ID 的可取得狀態。0/7 進入建置、驗證與發布，發布 job 使用 `nuget-org-packages` environment，透過 Trusted Publishing 為組織取得短效金鑰。1–6/7 會在建置與上傳前停止。7/7 直接從公開 feed 執行驗收。兩邊的發布 job 只上傳各自同一次執行已驗證的 artifact。[GitHub Packages workflow](../../.github/workflows/publish-github.yml) · [NuGet.org workflow](../../.github/workflows/publish-nuget.yml)
3. 在 GitHub Packages 核對可見性與 repository linkage。以 SDK 8 和 10 從各自 feed 還原，核對來源、版號及 tag 對應的來源提交，再執行 consumer 驗證。有本次發布 artifact 時，比對成品內容，NuGet.org 的比對使用簽署前的內容雜湊。NuGet.org 已齊備版本的免上傳驗收也查驗套件簽章，成品與原 artifact 的內容一致性須有原始成品可供比對。首次 NuGet.org 發布另確認七個 ID 的 Owner 為 ArchPrecept。
4. 上傳後的索引或 consumer 檢查失敗，待 feed 可用後重跑驗收。NuGet.org 七包可取得後，也可用既有 tag 手動執行免上傳驗收。若確認只有部分套件已上傳，保留原 run 的 artifact 與 SHA256SUMS，逐包核對已接受版本及原始內容，只從原 artifact 補送已確認缺少的項目。每個已發布的 ID 與版本均不可覆寫。
5. 各平台通過實際安裝驗收後，更新對應的公開安裝文件。

## 發布要求觸發的文件與規則檢查

套件發布須在推送發布 tag 或手動啟動發布 workflow 前完成 AI 輔助的語意審查，核對本版規則、文件與實際成品。網站發布須在推送會觸發部署的更新至 `main` 或手動啟動部署前完成同一項審查，核對變更的文件、對應套件版本及實際閱讀路徑。一併發布時，兩個範圍均須檢查。語意審查與 GitHub Actions 建置及測試皆為必要發布檢查。

在能完成相同檢查的前提下，優先採用執行成本較低的方式。

### 檢查範圍與交付

1. 確認發布 repository、最近實際發布的來源、候選提交、目標版號及套件清單。核對發布基線到候選的完整差異，以及工作樹中會影響成品的變更。文件發布以最近的網站版本為基線，首次網站部署則對照其說明的已發布套件。無法確認基線時揭露缺口。
2. 每次核對 README、使用指南、版本政策及發布說明中的版本、安裝方式、平台、套件 ID 與交付能力。依變更追查 Diagnostic 文件、規則設計理由、方法論來源、產品決策／PRD、`rules/catalog.xml`、`rules/dotnet/bindings.xml`、schema、Analyzer predicate、公開契約／API XML、測試與 samples。核對連結及其內容，交叉比對預設值、Profile、severity、角色辨識、限制及驗收聲明。
3. 確認實際 pack 輸入、隨包 README 與 XML 一致，分別核對原始碼文件、封裝內容與 feed consumer 可讀性，並依版本政策判定升版。Preview 文件須如實描述當版交付。首個正式版須完成下節全部條件。[合併與升版判準](../../docs/releases/version-policy.md#合併與升版判準)
4. 審查結論須辨識候選提交、發布基線、已檢查及未評估範圍。每項落差列出文件或程式位置、對照來源、修正方向及是否阻擋發布。
5. 當版說明錯誤、規則與實作不一致、驗收聲明超出實際結果，或缺少必要發布證據時，須修正或釐清後才發布。文件修正須符合有效的產品政策。涉及 Analyzer 行為或政策變更時，依其需求與驗收條件另行處理。未結 Issue 依其對當版交付的影響判斷。
6. 修正後複查相關差異、連結與必要的行為證據，確認最終候選提交。候選內容再變更時，針對受影響範圍複查。仍有必要檢查未完成時，列出缺口並暫緩發布。

## 首個正式版條件

`0.1.0` 共同交付 Analyzer、Domain、Application、Domain.EventSourcing、Messaging、Application.Messaging 與 Templates。交付範圍包括已文件化的 Analyzer 規則、自有角色映射、Domain 與 Event Sourcing 能力契約、starter、Domain／Application items、薄入口及採用者自訂的直接組件邊界測試。獨立 Architecture Testing 類別庫、傳遞依賴圖、Conformance CLI 與 IDE 外掛留待後續版本。[範本指南](../../docs/dotnet/templates.md) · [組件邊界測試](../../docs/dotnet/architecture-testing.md)

1. 每條公開產品規則須交代外部方法論或原作者來源、來源支持範圍、產品選擇、理由與代價，並說明與相關方法論的對齊或加強。設定與範圍 Diagnostic 須說明其證據契約。缺少權威來源時須明列缺口。[規則設計依據](../../docs/product/rule-design-rationale.md) · [方法論來源](../../docs/product/methodology-references.md)
2. 每個套件須具備完整使用說明，涵蓋安裝與認證前提、支援平台、採用模式、最小範例、設定、角色與相依邊界、失敗修正與已知限制。Analyzer-only 與 custom-contract 採用模式須能獨立使用。[安裝指南](../../docs/dotnet/getting-started.md) · [套件使用指南](../../docs/dotnet/package-usage.md)
3. 公開 API 的 XML 文件須供人與 AI 讀取，說明責任、不變條件、所有權或可變性、生命週期與限制。XML 須提供有意義的 `summary`，並按簽章及行為補充 `typeparam`、`param`、`returns` 或 `value`、`exception` 與必要的 `remarks`。須核對原始註解、生成的 XML、隨 `.nupkg` 交付的內容及從 feed 還原後的型別與成員文件。
4. 完成建置、測試、套件、發布前文件與規則檢查、來源及授權檢查。原始碼、文件及封裝須保留適用授權與歸屬，第三方內容須符合其再散布條款。[LICENSE](../../LICENSE) · [NOTICE](../../NOTICE) · [第三方授權聲明](../../THIRD-PARTY-NOTICES.md)
5. 在 NuGet.org 確認七個套件 ID 的組織所有權並完成 SDK 8 與 10 的匿名還原及套件驗收。官網的穩定版導覽須可開啟該版的固定文件與 NuGet.org 安裝說明。

<a id="rust-release"></a>
## Rust 獨立發行規劃

[Rust CI](../../.github/workflows/rust.yml) 針對 Rust、規則與共用驗收的 PR 執行 [Test-Workspace.ps1](../../eng/rust/Test-Workspace.ps1)，不持有發布權限。現階段只有本機試用。兩個 crate 的 `publish = false` 和 CLI 的本機 path 相依維持不變。

1. 先確認 [crate 名稱、數量與 API](../product/rust-analysis.md)。Rust 版本由 `src/rust/Cargo.toml` 管理。規劃以 `rust-v<semver>` 標記同一版的核心與 CLI，與 .NET 的 `v*`、NuGet 版號及穩定版文件索引分開。未建立 Rust 發布 workflow。
2. 同一提交執行 Rust CI、[跨語言對照](../../tests/conformance/README.md)及受影響的 .NET 檢查。變更共用政策時兩側都要核對。試用範圍沿各自的 bindings 說明，不能由共用 ID 推定兩個語言的檢查等價。
3. 為 [Cargo 封裝](https://doc.rust-lang.org/cargo/commands/cargo-package.html)準備可獨立建置的核心。原始碼的 `include_str!` 使用 repository 根目錄檔案，`cargo package --list` 預設不會帶入這些 XML。規劃在隔離的封裝目錄從同一提交帶入 `catalog.xml`、`rust/bindings.xml` 和 Rust 設定 schema，逐檔核對內容，再讓嵌入路徑指向套件內的檔案。測試 fixture 含獨立 Cargo manifest，須連同測試驗證可用性，或只在原始碼執行測試並在封裝時排除這些測試。公開前一併核對 README、授權、第三方套件與最低 Rust 版本。
4. CLI 宣告與核心一致的[版本相依](https://doc.rust-lang.org/cargo/reference/specifying-dependencies.html#multiple-locations)。在未上架時，以解開的核心成品做本機替換，先驗證 CLI 封裝及兩個範例輸出。隔離副本已驗證此做法可行，尚未自動化發行。這個替換只用於離線驗收。
5. 確認 crates.io 帳號、名稱與發布權限並取得發布授權後，先發布核心，確認 registry 可取得該版，再移除本機替換，驗證並發布 CLI。另用乾淨的 consumer 從 registry 驗證 dev-dependency 和子命令。依 [Cargo 發行指南](https://doc.rust-lang.org/cargo/reference/publishing.html)核對實際成品，不將本機結果列為 registry 驗收。

## 文件發布

`docs/` 的 Markdown、`.github/workflows/docfx/` 的建置程式與設定、文件工作流程、`Build-Documentation.ps1` 及 `.config/dotnet-tools.json` 變更，會在以 `main` 為目標的 PR 執行建置檢查，在推送至 `main` 時建置並部署。根手冊與其 API 文件取自觸發建置的提交。每個固定版本取自已登錄的發布 tag 提交，並使用該提交的 Contracts、XML 註解、DocFX 建置程式、設定與工具版本。原始碼連結亦指向對應提交。

所有版本共用[網站主題](../../.github/workflows/docfx/theme/)。建置時只將目前的 `public/` 靜態資源和 `token.json` 介面用語套用到各版的暫存副本。固定版保留當時的首頁、導覽、文章、API 與連結。調整主題時，請一併預覽舊版的長導覽列及 API 頁面。

1. 在本機準備及檢查候選文件。使用 `Build-Documentation.ps1 -ScratchRoot <暫存目錄> -OutputDirectory <新輸出目錄> -CandidateVersion 0.1.0`，輸出候選標記、`stable/` 導覽和 `versions/0.1.0/` 文件。本機 HTTP 預覽將輸出目錄掛載在 `/ArchPrecept/`。內容讀取目前工作樹，原始碼連結指向目前 HEAD。發布前將最終網站來源納入同一份受審查的候選提交。[本機與 CI 建置入口](../../.github/workflows/scripts/Build-Documentation.ps1)
2. 套件從該版 tag 發布且通過 NuGet.org 匿名安裝驗收後，於 [versions.txt](../../.github/workflows/docfx/versions.txt) 依發布順序新增一行版號，例如 `0.1.0`。建置會解析對應的 annotated tag，為每筆登錄保留 `/versions/<版本>/`，根手冊可查閱各固定版，`/stable/` 提供最後一筆的手冊與安裝入口。首版登錄前，部署只提供根手冊，候選版入口僅在本機預覽時生成。
3. 完成發布前審查後，將網站來源變更推送至 `main`，或在 Actions 手動選取 `main` 並啟用 `deploy`。手動執行預設只驗證建置。工作流程部署 DocFX 靜態成品到 GitHub Pages 的 `/ArchPrecept/` 專案路徑。同一 PR 的新執行可取消舊建置，`main` 的自動與手動部署共用獨立佇列。[文件工作流程](../../.github/workflows/documentation.yml)
4. 從公開首頁實際開啟安裝指南、Price 範例與 APDDD1018 修正說明。確認部署來源、套件版本、站內連結與靜態資源。首個正式版發布時，由首頁開啟 `/ArchPrecept/stable/`，再檢查 `/ArchPrecept/versions/0.1.0/` 的固定手冊及 `/ArchPrecept/versions/0.1.0/getting-started.html` 的 NuGet.org 安裝說明。需要回復根手冊時，在 `main` 恢復已知正確的 `docs/` 內容並觸發重新部署。
