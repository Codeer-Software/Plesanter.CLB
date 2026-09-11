-- Pleasanter の「設備台帳」サイト (記録テーブル = Results) を設備として読む。
-- 列対応: 設備ID=ClassA / 設備名=Title / 種別=ClassB / 状態=Status / 担当者=ClassC / 設置場所=ClassD / 最終点検日=DateA / 温度=NumA / X=NumB / Y=NumC / 備考=DescriptionA
-- 状態→マーカー色 (正常=緑 / 要点検=黄 / 故障=赤 / 停止中=グレー) もここで決める。読み取り専用。
SELECT r."ResultId" AS id,
       r."ClassA" AS equipment_code,
       r."Title" AS name,
       r."ClassB" AS equipment_type,
       r."Status" AS status,
       CASE r."Status" WHEN 100 THEN '正常' WHEN 200 THEN '要点検' WHEN 300 THEN '故障' WHEN 400 THEN '停止中' ELSE '' END AS status_text,
       r."ClassC" AS owner,
       r."ClassD" AS location,
       r."DateA" AS last_inspected,
       r."NumA" AS temperature,
       r."NumB" AS pos_x,
       r."NumC" AS pos_y,
       r."DescriptionA" AS note,
       CASE r."Status" WHEN 100 THEN '#28a745' WHEN 200 THEN '#f0ad00' WHEN 300 THEN '#dc3545' ELSE '#6c757d' END AS marker_color,
       r."Ver" AS ver,
       (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo') AS updated_time,
       u."Name" AS updator_name
  FROM "Results" r
  LEFT JOIN "Users" u ON u."UserId" = r."Updator"
 WHERE r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '設備台帳')
