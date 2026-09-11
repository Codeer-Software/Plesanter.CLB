-- PleasanterPart: Pleasanter サイト「部品マスタ」(Results) を SELECT
-- 列対応: 品番=ClassA / 品名=Title / カテゴリ=ClassB / メーカー=ClassC / 単位=ClassD / 単価=NumA / 在庫数=NumB
SELECT r."ResultId" AS id,
       r."ClassA" AS code,
       r."Title" AS name,
       r."ClassB" AS category,
       r."ClassC" AS maker,
       r."ClassD" AS unit,
       r."NumA" AS unit_price,
       r."NumB" AS stock,
       r."ClassA" || '  ' || r."Title" AS display_name
  FROM "Results" r
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '部品マスタ')
