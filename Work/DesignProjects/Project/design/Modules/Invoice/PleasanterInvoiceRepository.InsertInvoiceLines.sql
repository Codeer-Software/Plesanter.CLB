-- PleasanterInvoiceRepository.InsertInvoiceLines: 請求明細を JSON 配列 (@lines_json) から Pleasanter サイト「請求明細」に追加する (InsertInvoice と同じ Submit = 同一トランザクション)
--   @lines_json = [{"description":"品名","quantity":1,"unit":"個","unit_price":100,"amount":100,"note":""}, ...]
--   親の請求書は @invoice_no (ClassA) で直前に追加した行 (ResultId 最大) を引く。Links (Destination=請求書, Source=明細) も書いて Pleasanter の「リンク」表示に出す
WITH me AS (
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), me_user AS (
  SELECT me.user_id, u."Name" AS user_name FROM me LEFT JOIN "Users" u ON u."UserId" = me.user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '請求書') AS invoice_site_id,
         (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '請求明細') AS line_site_id
), hdr AS (
  SELECT r."ResultId" AS invoice_id FROM "Results" r CROSS JOIN site
   WHERE r."SiteId" = site.invoice_site_id AND r."ClassA" = @invoice_no
   ORDER BY r."ResultId" DESC LIMIT 1
), lines AS (
  SELECT x.description, x.quantity, x.unit, x.unit_price, x.amount, x.note,
         nextval(pg_get_serial_sequence('"Items"', 'ReferenceId')) AS new_id
    FROM jsonb_to_recordset(CAST(@lines_json AS jsonb)) AS x(description text, quantity numeric, unit text, unit_price numeric, amount numeric, note text)
), new_items AS (
  INSERT INTO "Items" ("ReferenceId", "ReferenceType", "SiteId", "Title", "FullText", "SearchIndexCreatedTime", "Creator", "Updator")
  SELECT l.new_id, 'Results', site.line_site_id, l.description,
         concat_ws(' ', '請求明細', l.description, @invoice_no, me_user.user_name),
         (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'), me_user.user_id, me_user.user_id
    FROM lines l CROSS JOIN site CROSS JOIN me_user
  RETURNING "ReferenceId"
), new_res AS (
  INSERT INTO "Results" ("SiteId", "ResultId", "Ver", "Title", "Status", "Manager", "Owner", "ClassA", "ClassB", "NumA", "NumB", "NumC", "DescriptionA", "Creator", "Updator")
  SELECT site.line_site_id, l.new_id, 1, l.description, 100, me.user_id, me.user_id,
         CAST(hdr.invoice_id AS text), l.unit, l.quantity, l.unit_price, l.amount, l.note, me.user_id, me.user_id
    FROM lines l CROSS JOIN site CROSS JOIN hdr CROSS JOIN me
  RETURNING "ResultId"
)
INSERT INTO "Links" ("DestinationId", "SourceId", "Creator", "Updator")
SELECT hdr.invoice_id, new_res."ResultId", me.user_id, me.user_id
  FROM new_res CROSS JOIN hdr CROSS JOIN me
