-- PleasanterOrderRepository.SaveOrderHeader: 発注 (ヘッダ) を 1 件 追加 or 更新する。@order_id が空なら追加。
-- Pleasanter 本体 (ResultModel.Create / Update) と同じ内部項目を処理する: Items(採番/FullText) / Results(Ver, Results_history) / Updator / UpdatedTime
WITH me AS (
  -- CLB の現在ユーザー(SSO で作られた AppUser のログインID = Pleasanter の LoginId) を Pleasanter の UserId に解決する。見つからなければ Administrator(1)
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), me_user AS (
  SELECT me.user_id, u."Name" AS user_name FROM me LEFT JOIN "Users" u ON u."UserId" = me.user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '発注') AS site_id
), cur AS (
  SELECT r.*, (r."Updator" <> me.user_id
               OR (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo')::date <> (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo')::date) AS ver_up
  FROM "Results" r CROSS JOIN me CROSS JOIN site
  WHERE NULLIF(@order_id, '') IS NOT NULL AND r."ResultId" = CAST(NULLIF(@order_id, '') AS bigint) AND r."SiteId" = site.site_id
), hist AS (
  INSERT INTO "Results_history" ("SiteId", "UpdatedTime", "ResultId", "Ver", "Title", "Body", "Status", "Manager", "Owner", "Locked", "ClassA", "ClassB", "ClassC", "ClassD", "ClassE", "ClassF", "ClassG", "ClassH", "ClassI", "ClassJ", "ClassK", "ClassL", "ClassM", "ClassN", "ClassO", "ClassP", "ClassQ", "ClassR", "ClassS", "ClassT", "ClassU", "ClassV", "ClassW", "ClassX", "ClassY", "ClassZ", "NumA", "NumB", "NumC", "NumD", "NumE", "NumF", "NumG", "NumH", "NumI", "NumJ", "NumK", "NumL", "NumM", "NumN", "NumO", "NumP", "NumQ", "NumR", "NumS", "NumT", "NumU", "NumV", "NumW", "NumX", "NumY", "NumZ", "DateA", "DateB", "DateC", "DateD", "DateE", "DateF", "DateG", "DateH", "DateI", "DateJ", "DateK", "DateL", "DateM", "DateN", "DateO", "DateP", "DateQ", "DateR", "DateS", "DateT", "DateU", "DateV", "DateW", "DateX", "DateY", "DateZ", "DescriptionA", "DescriptionB", "DescriptionC", "DescriptionD", "DescriptionE", "DescriptionF", "DescriptionG", "DescriptionH", "DescriptionI", "DescriptionJ", "DescriptionK", "DescriptionL", "DescriptionM", "DescriptionN", "DescriptionO", "DescriptionP", "DescriptionQ", "DescriptionR", "DescriptionS", "DescriptionT", "DescriptionU", "DescriptionV", "DescriptionW", "DescriptionX", "DescriptionY", "DescriptionZ", "CheckA", "CheckB", "CheckC", "CheckD", "CheckE", "CheckF", "CheckG", "CheckH", "CheckI", "CheckJ", "CheckK", "CheckL", "CheckM", "CheckN", "CheckO", "CheckP", "CheckQ", "CheckR", "CheckS", "CheckT", "CheckU", "CheckV", "CheckW", "CheckX", "CheckY", "CheckZ", "AttachmentsA", "AttachmentsB", "AttachmentsC", "AttachmentsD", "AttachmentsE", "AttachmentsF", "AttachmentsG", "AttachmentsH", "AttachmentsI", "AttachmentsJ", "AttachmentsK", "AttachmentsL", "AttachmentsM", "AttachmentsN", "AttachmentsO", "AttachmentsP", "AttachmentsQ", "AttachmentsR", "AttachmentsS", "AttachmentsT", "AttachmentsU", "AttachmentsV", "AttachmentsW", "AttachmentsX", "AttachmentsY", "AttachmentsZ", "Comments", "Creator", "Updator", "CreatedTime")
  SELECT cur."SiteId", cur."UpdatedTime", cur."ResultId", cur."Ver", cur."Title", cur."Body", cur."Status", cur."Manager", cur."Owner", cur."Locked", cur."ClassA", cur."ClassB", cur."ClassC", cur."ClassD", cur."ClassE", cur."ClassF", cur."ClassG", cur."ClassH", cur."ClassI", cur."ClassJ", cur."ClassK", cur."ClassL", cur."ClassM", cur."ClassN", cur."ClassO", cur."ClassP", cur."ClassQ", cur."ClassR", cur."ClassS", cur."ClassT", cur."ClassU", cur."ClassV", cur."ClassW", cur."ClassX", cur."ClassY", cur."ClassZ", cur."NumA", cur."NumB", cur."NumC", cur."NumD", cur."NumE", cur."NumF", cur."NumG", cur."NumH", cur."NumI", cur."NumJ", cur."NumK", cur."NumL", cur."NumM", cur."NumN", cur."NumO", cur."NumP", cur."NumQ", cur."NumR", cur."NumS", cur."NumT", cur."NumU", cur."NumV", cur."NumW", cur."NumX", cur."NumY", cur."NumZ", cur."DateA", cur."DateB", cur."DateC", cur."DateD", cur."DateE", cur."DateF", cur."DateG", cur."DateH", cur."DateI", cur."DateJ", cur."DateK", cur."DateL", cur."DateM", cur."DateN", cur."DateO", cur."DateP", cur."DateQ", cur."DateR", cur."DateS", cur."DateT", cur."DateU", cur."DateV", cur."DateW", cur."DateX", cur."DateY", cur."DateZ", cur."DescriptionA", cur."DescriptionB", cur."DescriptionC", cur."DescriptionD", cur."DescriptionE", cur."DescriptionF", cur."DescriptionG", cur."DescriptionH", cur."DescriptionI", cur."DescriptionJ", cur."DescriptionK", cur."DescriptionL", cur."DescriptionM", cur."DescriptionN", cur."DescriptionO", cur."DescriptionP", cur."DescriptionQ", cur."DescriptionR", cur."DescriptionS", cur."DescriptionT", cur."DescriptionU", cur."DescriptionV", cur."DescriptionW", cur."DescriptionX", cur."DescriptionY", cur."DescriptionZ", cur."CheckA", cur."CheckB", cur."CheckC", cur."CheckD", cur."CheckE", cur."CheckF", cur."CheckG", cur."CheckH", cur."CheckI", cur."CheckJ", cur."CheckK", cur."CheckL", cur."CheckM", cur."CheckN", cur."CheckO", cur."CheckP", cur."CheckQ", cur."CheckR", cur."CheckS", cur."CheckT", cur."CheckU", cur."CheckV", cur."CheckW", cur."CheckX", cur."CheckY", cur."CheckZ", cur."AttachmentsA", cur."AttachmentsB", cur."AttachmentsC", cur."AttachmentsD", cur."AttachmentsE", cur."AttachmentsF", cur."AttachmentsG", cur."AttachmentsH", cur."AttachmentsI", cur."AttachmentsJ", cur."AttachmentsK", cur."AttachmentsL", cur."AttachmentsM", cur."AttachmentsN", cur."AttachmentsO", cur."AttachmentsP", cur."AttachmentsQ", cur."AttachmentsR", cur."AttachmentsS", cur."AttachmentsT", cur."AttachmentsU", cur."AttachmentsV", cur."AttachmentsW", cur."AttachmentsX", cur."AttachmentsY", cur."AttachmentsZ", cur."Comments", cur."Creator", cur."Updator", cur."CreatedTime" FROM cur WHERE cur.ver_up
), upd AS (
  UPDATE "Results" r
     SET "Title" = @title,
         "Status" = CAST(@status AS integer),
         "ClassA" = @order_no,
         "ClassB" = @supplier,
         "ClassC" = @owner,
         "DateA" = @order_date,
         "DateB" = @due_date,
         "NumA" = @subtotal,
         "NumB" = @tax,
         "NumC" = @total,
         "DescriptionA" = @note,
         "Ver" = r."Ver" + CASE WHEN cur.ver_up THEN 1 ELSE 0 END,
         "Updator" = me.user_id,
         "UpdatedTime" = CURRENT_TIMESTAMP
    FROM cur CROSS JOIN me
   WHERE r."ResultId" = cur."ResultId"
  RETURNING r.*
), upd_items AS (
  UPDATE "Items" i
     SET "Title" = upd."Title",
         "FullText" = concat_ws(' ', '発注', upd."ClassA", upd."Title", upd."ClassB", upd."ClassC", CASE upd."Status" WHEN 100 THEN '下書き' WHEN 200 THEN '発注済' WHEN 300 THEN '入荷済' WHEN 400 THEN '取消' ELSE '' END, upd."DescriptionA", me_user.user_name),
         "SearchIndexCreatedTime" = (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'),
         "Updator" = me_user.user_id,
         "UpdatedTime" = CURRENT_TIMESTAMP
    FROM upd CROSS JOIN me_user
   WHERE i."ReferenceId" = upd."ResultId"
  RETURNING i."ReferenceId"
), new_item AS (
  INSERT INTO "Items" ("ReferenceType", "SiteId", "Title", "FullText", "SearchIndexCreatedTime", "Creator", "Updator")
  SELECT 'Results', site.site_id, @title,
         concat_ws(' ', '発注', @order_no, @title, @supplier, @owner, CASE CAST(@status AS integer) WHEN 100 THEN '下書き' WHEN 200 THEN '発注済' WHEN 300 THEN '入荷済' WHEN 400 THEN '取消' ELSE '' END, @note, me_user.user_name),
         (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'), me_user.user_id, me_user.user_id
    FROM site CROSS JOIN me_user
   WHERE NOT EXISTS (SELECT 1 FROM cur)
  RETURNING "ReferenceId", "SiteId"
), new_res AS (
  INSERT INTO "Results" ("SiteId", "ResultId", "Ver", "Title", "Status", "Manager", "Owner", "ClassA", "ClassB", "ClassC", "DateA", "DateB", "NumA", "NumB", "NumC", "DescriptionA", "Creator", "Updator")
  SELECT new_item."SiteId", new_item."ReferenceId", 1, @title, CAST(@status AS integer), me.user_id, me.user_id,
         @order_no, @supplier, @owner, @order_date, @due_date, @subtotal, @tax, @total, @note, me.user_id, me.user_id
    FROM new_item CROSS JOIN me
  RETURNING "ResultId"
)
SELECT COALESCE((SELECT "ResultId" FROM upd), (SELECT "ResultId" FROM new_res)) AS result_id;
