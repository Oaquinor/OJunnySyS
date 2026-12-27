# Workspace experience audit — scope and verification

Base b9e14c24493578bdb81ad9f6b1022964c18e0bb9. Candidate only; no production or schema changes.

| Area | Evidence and change | Actual validation status |
|---|---|---|
| Shell | MainLayout, NavMenu: mobile logo and session block occupied ~174px before content in previous real 390px screenshots. Compact shell, menu-reachable session actions, sticky desktop sidebar and company bar. Module permission filtering not changed. | Pending candidate UI |
| Shared page heading | PageHeader used stacked header/actions until 2xl; earlier 1440 captures show extra row. New desktop responsive title/action alignment, mobile wrapping, visible primary actions. | Pending candidate UI |
| POS | PosClientPage has dedicated WASM shell, two work areas and guarded checkout; added scoped sticky checkout dock for mobile. Checkout, parked sales and permissions unchanged. | Pending candidate UI |
| Customers | Customers.razor existing create/edit modal used shared modal styles and lacked dialog label; adds label and bounded scroll + sticky action. | Pending create/cancel UI |
| Suppliers | Suppliers.razor new/edit had footer at bottom of scrolling container; standardized sticky action footer. | Pending create/cancel UI |
| Inventory | Products.razor editor uses existing form state and image/stock fields; adds dialog labeling and sticky footer. Shared list toolbar/table contrast/heading rhythm. | Pending editor UI |
| Sales and invoice | Sales and SalesInvoiceNew use shared PageHeader and existing permissions. Invoice state, preview and emit remain unchanged. | Pending draft/preview UI |
| Purchases | Purchases.razor existing order/receipt and supplier links; shared header/toolbar retained, no receipt changes. | Pending draft/receipt UI |
| Cash/receivables/payables/accounting | Cash register, payment and accounting forms use shared PageHeader; no accounts, dates, balances, permissions, posting or financial rules changed. | Pending interaction QA |
| Configuration | Settings uses shared PageHeader; shared modal styles and focus treatment. Tenant/security/printing untouched. | Pending navigation |
| Restaurant | Restaurant.razor exists; replaced bespoke header with shared component and standardized primary/secondary controls without changing table/comanda/cash rules. | Pending draft/cancel UI |
| Reports | Existing signed distribution and reconciliation preserved, payment composition donut only for nonnegative totals and textual legend/percentages, negative or zero totals retain signed bars. No fabricated data. | Pending candidate visual QA; baseline b9e14c2 previously verified on synthetic one-row record |

## QA gate
One isolated Release build; 390/1440 screenshots of customer editor, product editor, POS (and restaurant if authorized); open and cancel without saving; verify menu/logout visible on expand, no horizontal viewport overflow, checkout still role/shift gated; report composition against known synthetic data. Candidate must not be promoted before these checks. The local machine disconnected during this iteration; baseline previous QA is not new visual proof.
