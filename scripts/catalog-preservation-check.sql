SELECT json_build_object(
 'existingProducts',(SELECT md5(coalesce(string_agg(row_to_json(p)::text,';' ORDER BY p.id),'')) FROM ripplers.products p WHERE NOT EXISTS(SELECT 1 FROM ripplers.product_tags pt JOIN ripplers.tags t ON t.id=pt.tag_id WHERE pt.product_id=p.id AND t.name LIKE 'migration-shopify-%')),
 'existingVariants',(SELECT md5(coalesce(string_agg(row_to_json(v)::text,';' ORDER BY v.id),'')) FROM ripplers.product_variants v WHERE NOT EXISTS(SELECT 1 FROM ripplers.product_tags pt JOIN ripplers.tags t ON t.id=pt.tag_id WHERE pt.product_id=v.product_id AND t.name LIKE 'migration-shopify-%')),
 'existingMedia',(SELECT md5(coalesce(string_agg(row_to_json(m)::text,';' ORDER BY m.id),'')) FROM ripplers.product_media m WHERE NOT EXISTS(SELECT 1 FROM ripplers.product_tags pt JOIN ripplers.tags t ON t.id=pt.tag_id WHERE pt.product_id=m.product_id AND t.name LIKE 'migration-shopify-%')),
 'inventory',(SELECT md5(coalesce(string_agg(row_to_json(b)::text,';' ORDER BY variant_id,location_id),'')) FROM ripplers.inventory_balances b),
 'users',(SELECT md5(coalesce(string_agg(row_to_json(u)::text,';' ORDER BY id),'')) FROM ripplers.users u),
 'customers',(SELECT count(*) FROM ripplers.customers), 'orders',(SELECT count(*) FROM ripplers.customer_orders),
 'shipping',(SELECT md5(coalesce(string_agg(row_to_json(s)::text,';' ORDER BY id),'')) FROM ripplers.shipping_rates s),
 'checkout',(SELECT value FROM ripplers.commerce_settings WHERE key='Checkout'));
