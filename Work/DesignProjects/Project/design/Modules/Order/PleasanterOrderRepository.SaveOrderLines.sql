-- PleasanterOrderRepository.SaveOrderLines: 発注明細を JSON 配列 (@lines_json) の内容に同期する (SaveOrderHeader と同じ Submit = 同一トランザクション)
--   @lines_json = [{"line_id":"<既存明細の ResultId。新規なら空>","part_id":"<部品の ResultId>","quantity":1,"unit_price":100,"amount":100,"note":""}, ...]
--   1) JSON に無い既存明細は物理削除 (Results / Items / Links)。デモ簡略化: Pleasanter のごみ箱 (Results_deleted) には入れない
--   2) line_id のある明細は更新 (Results / Items / Links の部品リンク)
--   3) line_id の無い明細は追加 (Items の ReferenceId を採番 → Results → Links: 発注へのリンク + 部品へのリンク)
WITH me AS (
  -- CLB の現在ユーザー(SSO で作られた AppUser のログインID = Pleasanter の LoginId) を Pleasanter の UserId に解決する。見つからなければ Administrator(1)
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), me_user AS (
  SELECT me.user_id, u."Name" AS user_name FROM me LEFT JOIN "Users" u ON u."UserId" = me.user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注') AS order_site_id,
         (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注明細') AS line_site_id,
         (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '部品マスタ') AS part_site_id
), hdr AS (
  SELECT r."ResultId" AS order_id FROM "Results" r CROSS JOIN site
   WHERE r."SiteId" = site.order_site_id AND r."ClassA" = @order_no
   ORDER BY r."ResultId" DESC LIMIT 1
), lines AS (
  SELECT x.line_id, x.part_id, x.quantity, x.unit_price, x.amount, x.note
    FROM jsonb_to_recordset(CAST(@lines_json AS jsonb)) AS x(line_id text, part_id text, quantity numeric, unit_price numeric, amount numeric, note text)
), part AS (
  SELECT r."ResultId" AS part_id, r."ClassA" AS part_code, r."Title" AS part_name
    FROM "Results" r CROSS JOIN site WHERE r."SiteId" = site.part_site_id
), existing AS (
  SELECT r."ResultId" FROM "Results" r CROSS JOIN site CROSS JOIN hdr
   WHERE r."SiteId" = site.line_site_id AND r."ClassA" = CAST(hdr.order_id AS text)
), del AS (
  DELETE FROM "Results" r USING existing e
   WHERE r."ResultId" = e."ResultId" AND NOT EXISTS (SELECT 1 FROM lines l WHERE l.line_id = CAST(e."ResultId" AS text))
  RETURNING r."ResultId"
), del_items AS (
  DELETE FROM "Items" i USING del WHERE i."ReferenceId" = del."ResultId" RETURNING i."ReferenceId"
), del_links AS (
  DELETE FROM "Links" k USING del WHERE k."SourceId" = del."ResultId" RETURNING k."SourceId"
), upd AS (
  UPDATE "Results" r
     SET "Title" = part.part_name,
         "ClassB" = l.part_id,
         "NumA" = l.quantity,
         "NumB" = l.unit_price,
         "NumC" = l.amount,
         "DescriptionA" = l.note,
         "Updator" = me.user_id,
         "UpdatedTime" = CURRENT_TIMESTAMP
    FROM lines l JOIN part ON CAST(part.part_id AS text) = l.part_id CROSS JOIN me
   WHERE l.line_id <> '' AND r."ResultId" = CAST(l.line_id AS bigint)
  RETURNING r."ResultId", r."Title", r."ClassB", part.part_code
), upd_items AS (
  UPDATE "Items" i
     SET "Title" = upd."Title",
         "FullText" = concat_ws(' ', '発注明細', upd.part_code, upd."Title", @order_no, me_user.user_name),
         "SearchIndexCreatedTime" = (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'),
         "Updator" = me_user.user_id,
         "UpdatedTime" = CURRENT_TIMESTAMP
    FROM upd CROSS JOIN me_user
   WHERE i."ReferenceId" = upd."ResultId"
  RETURNING i."ReferenceId"
), upd_links_del AS (
  -- 部品が変わった明細: 古い部品へのリンクを外す (発注へのリンクは残す)
  DELETE FROM "Links" k USING upd, hdr
   WHERE k."SourceId" = upd."ResultId" AND k."DestinationId" <> hdr.order_id AND k."DestinationId" <> CAST(upd."ClassB" AS bigint)
  RETURNING k."SourceId"
), upd_links_ins AS (
  INSERT INTO "Links" ("DestinationId", "SourceId", "Creator", "Updator")
  SELECT d.dest, upd."ResultId", me.user_id, me.user_id
    FROM upd CROSS JOIN hdr CROSS JOIN me
    CROSS JOIN LATERAL (VALUES (hdr.order_id), (CAST(upd."ClassB" AS bigint))) AS d(dest)
   WHERE NOT EXISTS (SELECT 1 FROM "Links" k WHERE k."SourceId" = upd."ResultId" AND k."DestinationId" = d.dest)
  RETURNING "SourceId"
), new_ids AS (
  SELECT l.*, nextval(pg_get_serial_sequence('"Items"', 'ReferenceId')) AS new_id
    FROM lines l WHERE l.line_id = ''
), new_items AS (
  INSERT INTO "Items" ("ReferenceId", "ReferenceType", "SiteId", "Title", "FullText", "SearchIndexCreatedTime", "Creator", "Updator")
  SELECT n.new_id, 'Results', site.line_site_id, part.part_name,
         concat_ws(' ', '発注明細', part.part_code, part.part_name, @order_no, me_user.user_name),
         (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'), me_user.user_id, me_user.user_id
    FROM new_ids n JOIN part ON CAST(part.part_id AS text) = n.part_id CROSS JOIN site CROSS JOIN me_user
  RETURNING "ReferenceId"
), new_res AS (
  INSERT INTO "Results" ("SiteId", "ResultId", "Ver", "Title", "Status", "Manager", "Owner", "ClassA", "ClassB", "NumA", "NumB", "NumC", "DescriptionA", "Creator", "Updator")
  SELECT site.line_site_id, n.new_id, 1, part.part_name, 100, me.user_id, me.user_id,
         CAST(hdr.order_id AS text), n.part_id, n.quantity, n.unit_price, n.amount, n.note, me.user_id, me.user_id
    FROM new_ids n JOIN part ON CAST(part.part_id AS text) = n.part_id CROSS JOIN site CROSS JOIN hdr CROSS JOIN me
  RETURNING "ResultId", "ClassB"
), new_links AS (
  INSERT INTO "Links" ("DestinationId", "SourceId", "Creator", "Updator")
  SELECT d.dest, new_res."ResultId", me.user_id, me.user_id
    FROM new_res CROSS JOIN hdr CROSS JOIN me
    CROSS JOIN LATERAL (VALUES (hdr.order_id), (CAST(new_res."ClassB" AS bigint))) AS d(dest)
  RETURNING "SourceId"
)
SELECT (SELECT COUNT(*) FROM del) AS deleted, (SELECT COUNT(*) FROM upd) AS updated, (SELECT COUNT(*) FROM new_res) AS inserted;
