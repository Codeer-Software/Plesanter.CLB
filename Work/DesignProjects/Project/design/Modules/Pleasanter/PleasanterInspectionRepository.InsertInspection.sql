-- PleasanterInspectionRepository.InsertInspection: 点検履歴に 1 件追加する (Pleasanter 本体の作成処理 ResultModel.Create と同じ内部項目を書く)
--   1) Items に行を追加して ReferenceId を採番 (ResultId = Items.ReferenceId)
--   2) Results に本体 (Ver=1, Creator/Updator, Manager/Owner=本人。CreatedTime/UpdatedTime は DB 既定の CURRENT_TIMESTAMP)
--   3) Links (設備台帳へのリンク列 ClassA → Destination=設備, Source=点検)。Pleasanter の画面はこのテーブルで「リンク」を表示する
--   4) Items.FullText / SearchIndexCreatedTime (検索用) は 1) の INSERT に含める
WITH me AS (
  -- CLB の現在ユーザー(SSO で作られた AppUser のログインID = Pleasanter の LoginId) を Pleasanter の UserId に解決する。見つからなければ Administrator(1)
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '点検履歴') AS site_id
), eq AS (
  SELECT r."ResultId", r."ClassA" AS code
    FROM "Results" r
   WHERE r."ResultId" = CAST(@equipment_id AS bigint) AND r."SiteId" = (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '設備台帳')
), me_user AS (
  SELECT me.user_id, u."Name" AS user_name FROM me LEFT JOIN "Users" u ON u."UserId" = me.user_id
), item AS (
  -- Items は同一文の CTE で INSERT した行を後続の UPDATE で見られない (同一スナップショット) ので、FullText もここで書く
  INSERT INTO "Items" ("ReferenceType", "SiteId", "Title", "FullText", "SearchIndexCreatedTime", "Creator", "Updator")
  SELECT 'Results', site.site_id,
         eq.code || ' 点検 ' || to_char(@inspected_at, 'YYYY/MM/DD'),
         concat_ws(' ', '点検履歴', eq.code || ' 点検 ' || to_char(@inspected_at, 'YYYY/MM/DD'), eq.code, @inspector, CASE p."Status" WHEN 100 THEN '正常' WHEN 200 THEN '注意' WHEN 300 THEN '異常' ELSE '' END, @comment, me_user.user_name),
         (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'),
         me_user.user_id, me_user.user_id
    FROM site CROSS JOIN eq CROSS JOIN me_user CROSS JOIN (SELECT CAST(@result AS integer) AS "Status") p
  RETURNING "ReferenceId", "SiteId", "Title"
), res AS (
  INSERT INTO "Results" ("SiteId", "ResultId", "Ver", "Title", "Status", "Manager", "Owner", "ClassA", "ClassB", "DateA", "NumA", "DescriptionA", "Creator", "Updator")
  SELECT item."SiteId", item."ReferenceId", 1, item."Title", CAST(@result AS integer), me.user_id, me.user_id,
         CAST(CAST(@equipment_id AS bigint) AS text), @inspector, @inspected_at, @temperature, @comment, me.user_id, me.user_id
    FROM item CROSS JOIN me
  RETURNING "ResultId"
), lnk AS (
  INSERT INTO "Links" ("DestinationId", "SourceId", "Creator", "Updator")
  SELECT CAST(@equipment_id AS bigint), res."ResultId", me.user_id, me.user_id
    FROM res CROSS JOIN me
  RETURNING "SourceId"
)
SELECT res."ResultId" FROM res;
