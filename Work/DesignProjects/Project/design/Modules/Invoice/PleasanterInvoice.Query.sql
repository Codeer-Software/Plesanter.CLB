-- PleasanterInvoice: Pleasanter サイト「請求書」(Results) を SELECT (AI 取込で登録した請求書の一覧・登録後の ResultId 引き直し)
-- 列対応: 請求書番号=ClassA / 件名=Title / 取引先=ClassB / 担当者=ClassC / 取込元=ClassD / 状態=Status / 請求日=DateA / 支払期限=DateB / 小計=NumA / 消費税=NumB / 合計=NumC / 備考=DescriptionA
-- ORDER BY は書かない (QuerySortType=System。並び順は呼び出し側の SortConditions)
SELECT r."ResultId" AS id,
       r."ClassA" AS invoice_no,
       r."Title" AS title,
       r."ClassB" AS supplier,
       r."ClassC" AS owner,
       r."Status" AS status,
       CASE r."Status" WHEN 100 THEN '未確認' WHEN 200 THEN '確認済' WHEN 300 THEN '支払済' WHEN 400 THEN '差戻' ELSE '' END AS status_text,
       r."DateA" AS invoice_date,
       r."DateB" AS due_date,
       r."NumA" AS subtotal,
       r."NumB" AS tax,
       r."NumC" AS total,
       r."DescriptionA" AS note,
       (SELECT COUNT(*) FROM "Results" l WHERE l."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '請求明細') AND l."ClassA" = CAST(r."ResultId" AS text)) AS line_count,
       r."Ver" AS ver,
       (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo') AS updated_time,
       u."Name" AS updator_name
  FROM "Results" r
  LEFT JOIN "Users" u ON u."UserId" = r."Updator"
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '請求書')
