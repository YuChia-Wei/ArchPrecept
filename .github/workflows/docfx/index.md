---
title: .NET 架構分析器與參考契約
_layout: landing
_disableAffix: true
_disableBreadcrumb: true
_disableNextArticle: true
---

<div id="archprecept-套件使用手冊"></div>

# ArchPrecept

在 C# 編譯時檢查架構規則。可以沿用專案裡的介面，也可以選用 ArchPrecept 提供的參考契約。

[.NET 安裝指南](dotnet/getting-started.md) {{stable}}

[Rust 原始碼試用](rust/getting-started.md)提供 Cargo 子命令與架構測試，支援範圍見指南。

{{notice}}

## 開始使用

- [<i class="bi bi-box-seam" aria-hidden="true"></i> **安裝分析器，確認規則有生效** 試著在查詢介面加上刪除方法，看看編譯器會在哪一行指出問題。](dotnet/getting-started.md)
- [<i class="bi bi-code-slash" aria-hidden="true"></i> **用範本建立第一個值物件** 從 dotnet new 建立的範例專案開始，加入代表價格的 Price 型別。](dotnet/templates.md)
- [<i class="bi bi-diagram-3" aria-hidden="true"></i> **沿用專案裡的領域模型** 在設定檔指定哪些介面代表實體、值物件或查詢服務。](product/analyzer-policy.md)

<div id="查詢建置診斷"></div>

## 查閱文件

- [<i class="bi bi-search" aria-hidden="true"></i> **查詢編譯器的診斷訊息** 依 APDDD 編號查閱觸發條件、程式碼範例和規則的限制。](diagnostics/README.md)
- [<i class="bi bi-wrench-adjustable" aria-hidden="true"></i> **為什麼把 setter 改成 private 還會出現 APDDD1018？** 以 Price 為例，看看值物件建立後還有哪些方式可以修改它的內容。](diagnostics/APDDD1018.md#修正指引)
- [<i class="bi bi-braces" aria-hidden="true"></i> **參考契約 API** 從領域模型開始，查閱各個型別的用途、方法參數、回傳值與使用限制。](xref:ArchPrecept.Contracts.Domain)
- [<i class="bi bi-journal-text" aria-hidden="true"></i> **套件使用手冊** 依需求選擇套件，查閱相依關係、整合範例與各版的變更。](manual.md)

<div id="產品範圍與方向"></div>

## 深入了解

- [<i class="bi bi-compass" aria-hidden="true"></i> **ArchPrecept 能檢查哪些問題？** 看看哪些規則可以交給編譯器，哪些設計決定還是要由團隊判斷。](product/README.md)
- [<i class="bi bi-book" aria-hidden="true"></i> **規則設計依據** 了解每條規則想避免的問題，以及採用這條規則要付出的代價。](product/rule-design-rationale.md)

<div id="依版本閱讀"></div>

[版本說明與發布紀錄](manual.md#依版本閱讀) · [支援平台與相容政策](releases/version-policy.md)
