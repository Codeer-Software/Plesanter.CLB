-- PleasanterInvoiceRepository.InsertInvoice: 請求書 (ヘッダ) を Pleasanter サイト「請求書」に 1 件追加する (AI 取込は常に新規)。
-- Pleasanter 本体 (ResultModel.Create) と同じ内部項目を処理する: Items (ReferenceId の採番 / Title / FullText) → Results (Ver=1, Creator / Updator = CLB の現在ユーザー)
WITH me AS (
  -- CLB の現在ユーザー (SSO で作られた AppUser のログインID = Pleasanter の LoginId) を Pleasanter の UserId に解決する。見つからなければ Administrator(1)
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), me_user AS (
  SELECT me.user_id, u."Name" AS user_name FROM me LEFT JOIN "Users" u ON u."UserId" = me.user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '請求書') AS site_id
), new_item AS (
  INSERT INTO "Items" ("ReferenceType", "SiteId", "Title", "FullText", "SearchIndexCreatedTime", "Creator", "Updator")
  SELECT 'Results', site.site_id, @title,
         concat_ws(' ', '請求書', @invoice_no, @title, @supplier, @owner, '未確認', @note, me_user.user_name),
         (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'), me_user.user_id, me_user.user_id
    FROM site CROSS JOIN me_user
  RETURNING "ReferenceId", "SiteId"
)
INSERT INTO "Results" ("SiteId", "ResultId", "Ver", "Title", "Status", "Manager", "Owner", "ClassA", "ClassB", "ClassC", "ClassD", "DateA", "DateB", "NumA", "NumB", "NumC", "DescriptionA", "Creator", "Updator")
SELECT new_item."SiteId", new_item."ReferenceId", 1, @title, 100, me.user_id, me.user_id,
       @invoice_no, @supplier, @owner, @source_file, @invoice_date, @due_date, @subtotal, @tax, @total, @note, me.user_id, me.user_id
  FROM new_item CROSS JOIN me
