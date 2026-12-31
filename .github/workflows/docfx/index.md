---
title: .NET 與 Rust 架構檢查及參考契約
_layout: landing
_disableAffix: true
_disableBreadcrumb: true
_disableNextArticle: true
---

<div id="archprecept-套件使用手冊"></div>

# ArchPrecept

在 C# 編譯或 Rust 架構測試中，找出領域模型、應用流程和外部服務之間不該出現的相依。兩種語言都能沿用自己的契約。

[.NET 安裝指南](dotnet/getting-started.md) [Rust 本機試用](rust/getting-started.md)

.NET 套件請對照{{stable}}。Rust 0.1.0 目前從原始碼試用，尚未上架至 crates.io。

{{notice}}

## 開始使用

- [<i class="bi bi-box-seam" aria-hidden="true"></i> **在 .NET 專案確認分析器有生效** 試著在查詢介面加上刪除方法，看看編譯器會在哪一行指出問題。](dotnet/getting-started.md)
- [<i class="bi bi-terminal" aria-hidden="true"></i> **用 Rust 檢查訂單何時讀取系統時間** 執行 Cargo 子命令，從診斷位置找出三次呼叫，再換一個型別試試。](rust/getting-started.md#跑一次範例)
- [<i class="bi bi-code-slash" aria-hidden="true"></i> **用 .NET 範本建立第一個值物件** 從 dotnet new 建立的範例專案開始，加入代表價格的 Price 型別。](dotnet/templates.md)
- [<i class="bi bi-diagram-3" aria-hidden="true"></i> **沿用自己的 C# 介面** 在設定檔指定哪些型別代表實體、值物件或查詢服務。](product/analyzer-policy.md)
- [<i class="bi bi-check2-square" aria-hidden="true"></i> **把架構檢查加進 cargo test** 在開發相依中加入分析核心，確認指定的規則確實執行。](rust/getting-started.md#從-cargo-test-執行)

<div id="查詢建置診斷"></div>

## 查閱文件

- [<i class="bi bi-search" aria-hidden="true"></i> **查詢 .NET 編譯器的診斷訊息** 依 APDDD 編號查閱觸發條件、程式碼範例和規則的限制。](diagnostics/README.md)
- [<i class="bi bi-list-check" aria-hidden="true"></i> **Rust 能檢查哪些規則？** 依角色查閱 28 條部分支援的規則，確認哪些相依需要明確設定，以及哪 4 條尚未實作。](rust/diagnostics.md)
- [<i class="bi bi-wrench-adjustable" aria-hidden="true"></i> **為什麼把 setter 改成 private 還會出現 APDDD1018？** 以 Price 為例，看看值物件建立後還有哪些方式可以修改它的內容。](diagnostics/APDDD1018.md#修正指引)
- [<i class="bi bi-braces" aria-hidden="true"></i> **.NET 參考契約 API** 從領域模型開始，查閱各個型別的用途、方法參數、回傳值與使用限制。](xref:ArchPrecept.Contracts.Domain)
- [<i class="bi bi-journal-code" aria-hidden="true"></i> **Rust 參考契約** 依用途選擇 crate，了解誰負責重播事件、保存資料和發布訊息。](rust/contracts.md)
- [<i class="bi bi-journal-text" aria-hidden="true"></i> **套件使用手冊** 依需求選擇套件，查閱相依關係、整合範例與各版的變更。](manual.md)

<div id="產品範圍與方向"></div>

## 深入了解

- [<i class="bi bi-compass" aria-hidden="true"></i> **ArchPrecept 能檢查哪些問題？** 看看哪些規則可以交給編譯器，哪些設計決定還是要由團隊判斷。](product/README.md)
- [<i class="bi bi-book" aria-hidden="true"></i> **規則設計依據** 了解每條規則想避免的問題，以及採用這條規則要付出的代價。](product/rule-design-rationale.md)

<div id="依版本閱讀"></div>

[.NET 版本說明與發布紀錄](manual.md#依版本閱讀) · [支援平台與相容政策](releases/version-policy.md)
