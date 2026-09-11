-- PleasanterOrder: Pleasanter サイト「発注」(Results) を SELECT
-- 列対応: 発注番号=ClassA / 件名=Title / 仕入先=ClassB / 担当者=ClassC / 状態=Status / 発注日=DateA / 納期=DateB / 小計=NumA / 消費税=NumB / 合計=NumC / 備考=DescriptionA
SELECT r."ResultId" AS id,
       r."ClassA" AS order_no,
       r."Title" AS title,
       r."ClassB" AS supplier,
       r."ClassC" AS owner,
       r."Status" AS status,
       CASE r."Status" WHEN 100 THEN '下書き' WHEN 200 THEN '発注済' WHEN 300 THEN '入荷済' WHEN 400 THEN '取消' ELSE '' END AS status_text,
       r."DateA" AS order_date,
       r."DateB" AS due_date,
       r."NumA" AS subtotal,
       r."NumB" AS tax,
       r."NumC" AS total,
       r."DescriptionA" AS note,
       (SELECT COUNT(*) FROM "Results" l WHERE l."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注明細') AND l."ClassA" = CAST(r."ResultId" AS text)) AS line_count,
       r."Ver" AS ver,
       (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo') AS updated_time,
       u."Name" AS updator_name
  FROM "Results" r
  LEFT JOIN "Users" u ON u."UserId" = r."Updator"
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注')
