# Changelog

## v0.1.2 Build 3 Experimental
- Detect changes to the active or most recent native menu, including saved edits and scheduled switches.
- Reload only native menu tiles, not the existing cart, seats or confirmation flow.
- Preserve category and search when possible; defer refresh while a native options popup or search input is active.
- Includes Build 2 larger orders and layout corrections. Live testing pending.

## v0.1.1 Build 2 Experimental
- Fixed first-row overlap by compacting the toolbar, reserving viewport space and checking actual grid geometry to add missing top padding.
- Moved quantity controls to the bottom-right of product tiles.
- Split cakes and brownies from bakery items.
- Increased the native two-item limit to 20 by default; configurable 2–50, independent toggle. Exact guard matching on both native pages; preserves native order construction, duplicate items, prices, options and confirmation.
- Build 1 live test confirmed visible categories and cart counts but reported overlap and two-item limit. Build 2 requires live retest.

## v0.1.0 Build 1 Experimental
- Added automatic product categories to takeaway and table orders.
- Added text search for display name and canonical product key.
- Added optional per-product count and native add/remove actions.
- Integrated optional shared Cafe Mod Manager settings.
- Preserved native catalog prices, option dialogs, seats, cart and checkout.
- Added category/search smoke tests and direct install ZIP checks in Windows CI.
- Pending live game validation, including world-space layout and input.
