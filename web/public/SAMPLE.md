# Demonstration catalogue

`sample-products.csv` contains invented product names/SKUs and public Shopify CDN demonstration URLs. Source: [Shopify CDN demonstration](https://cdn.shopify.com/). Image URLs were checked for HTTP 200 and JPEG content type on 2026-11-01. Availability can change; they are downloaded only through the normal protected preview/export flow, never directly by the browser.

The offline browser harness replaces outbound HTTP with local licensed pictures from `demo/` (see its `SOURCES.md`). Tests do not access Shopify or the Internet. The downloadable CSV is not a merchant export and contains no customer data.
