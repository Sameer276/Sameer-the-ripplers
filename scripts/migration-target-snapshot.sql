-- Read-only inspection; no catalog or inventory mutations.
SELECT json_build_object(
 'database',current_database(),
 'products',(SELECT coalesce(json_agg(json_build_object('id',id,'title',title,'slug',slug,'status',status)),'[]') FROM ripplers.products),
 'collections',(SELECT coalesce(json_agg(json_build_object('id',id,'name',name,'slug',slug,'status',status)),'[]') FROM ripplers.collections),
 'categories',(SELECT coalesce(json_agg(json_build_object('id',id,'name',name,'slug',slug)),'[]') FROM ripplers.categories),
 'vendors',(SELECT coalesce(json_agg(name),'[]') FROM ripplers.vendors),
 'productTypes',(SELECT coalesce(json_agg(name),'[]') FROM ripplers.product_types),
 'users',(SELECT count(*) FROM ripplers.users),
 'customers',(SELECT count(*) FROM ripplers.customers),
 'orders',(SELECT count(*) FROM ripplers.customer_orders),
 'checkoutEnabled',(SELECT (value::json->>'Enabled')::boolean FROM ripplers.commerce_settings WHERE key='Checkout'),
 'enabledRates',(SELECT count(*) FROM ripplers.shipping_rates WHERE enabled),
 'stockDigest',(SELECT md5(coalesce(string_agg(row_to_json(b)::text,';' ORDER BY variant_id,location_id),'')) FROM ripplers.inventory_balances b)
);
