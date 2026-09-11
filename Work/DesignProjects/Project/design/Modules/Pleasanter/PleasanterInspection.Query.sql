-- Pleasanter の「点検履歴」サイト (Results) を点検履歴として読む。
-- 列対応: 設備(設備台帳へのリンク列)=ClassA / 点検日時=DateA / 担当者=ClassB / 結果=Status / 温度=NumA / コメント=DescriptionA
SELECT r."ResultId" AS id,
       r."ClassA" AS equipment_id,
       r."DateA" AS inspected_at,
       r."ClassB" AS inspector,
       r."Status" AS result,
       CASE r."Status" WHEN 100 THEN '正常' WHEN 200 THEN '注意' WHEN 300 THEN '異常' ELSE '' END AS result_text,
       r."NumA" AS temperature,
       r."DescriptionA" AS comment,
       (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo') AS updated_time,
       u."Name" AS updator_name
  FROM "Results" r
  LEFT JOIN "Users" u ON u."UserId" = r."Updator"
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '点検履歴')
