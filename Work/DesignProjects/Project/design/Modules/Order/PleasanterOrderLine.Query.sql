-- PleasanterOrderLine: Pleasanter サイト「発注明細」(Results) を部品マスタと結合して SELECT
-- 列対応: 発注=ClassA (発注の ResultId) / 部品=ClassB (部品マスタの ResultId) / 品名=Title / 数量=NumA / 単価=NumB / 金額=NumC / 備考=DescriptionA
SELECT r."ResultId" AS id,
       r."ClassA" AS order_id,
       r."ClassB" AS part_id,
       p."ClassA" AS part_code,
       COALESCE(p."Title", r."Title") AS part_name,
       p."ClassD" AS unit,
       p."NumB" AS stock,
       r."NumA" AS quantity,
       r."NumB" AS unit_price,
       r."NumC" AS amount,
       r."DescriptionA" AS note
  FROM "Results" r
  LEFT JOIN "Results" p ON p."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '部品マスタ') AND CAST(p."ResultId" AS text) = r."ClassB"
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注明細')
