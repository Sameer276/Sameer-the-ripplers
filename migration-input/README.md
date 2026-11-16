Place one official Shopify **All products** UTF-8 CSV export here. Do not include
passwords, API tokens, customer exports or order exports. Keep the original row
order and quoted multiline descriptions intact. Then run from the repository root:

```powershell
& ./.tools/node/node-v24.22.2-win-x64/node.exe scripts/reconcile-shopify-export.mjs
```

This writes a comparison report only; it never imports or publishes records.
