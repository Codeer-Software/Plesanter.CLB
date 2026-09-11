-- PleasanterInspectionRepository.UpdateEquipmentLastInspection: 点検登録に合わせて設備台帳の 最終点検日 / 温度 を更新する (InsertInspection と同じ Submit = 同一トランザクション)
-- Pleasanter 本体 (ResultModel.Update) と同じ内部項目を処理する:
--   1) 更新者が変わる or 更新日(JST)が変わるとき、更新前の行を Results_history に退避して Ver+1 (AutoVerUpType=Default 相当)
--   2) Results: 値 + Updator + UpdatedTime (Pleasanter と同じく DB の CURRENT_TIMESTAMP)
--   3) Items: Title / FullText / SearchIndexCreatedTime / Updator / UpdatedTime
WITH me AS (
  -- CLB の現在ユーザー(SSO で作られた AppUser のログインID = Pleasanter の LoginId) を Pleasanter の UserId に解決する。見つからなければ Administrator(1)
  SELECT COALESCE((SELECT u."UserId" FROM "Users" u WHERE u."TenantId" = 1 AND u."LoginId" = @login_id AND u."Disabled" = false ORDER BY u."UserId" LIMIT 1), 1) AS user_id
), site AS (
  SELECT (SELECT MIN(s."SiteId") FROM "Sites" s WHERE s."TenantId" = 1 AND s."ReferenceType" = 'Results' AND s."Title" = '設備台帳') AS site_id
), cur AS (
  SELECT r.*, (r."Updator" <> me.user_id
               OR (r."UpdatedTime" AT TIME ZONE 'UTC' AT TIME ZONE 'Asia/Tokyo')::date <> (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo')::date) AS ver_up
  FROM "Results" r CROSS JOIN me CROSS JOIN site
  WHERE r."ResultId" = CAST(@equipment_id AS bigint) AND r."SiteId" = site.site_id
), hist AS (
  INSERT INTO "Results_history" ("SiteId", "UpdatedTime", "ResultId", "Ver", "Title", "Body", "Status", "Manager", "Owner", "Locked", "ClassA", "ClassB", "ClassC", "ClassD", "ClassE", "ClassF", "ClassG", "ClassH", "ClassI", "ClassJ", "ClassK", "ClassL", "ClassM", "ClassN", "ClassO", "ClassP", "ClassQ", "ClassR", "ClassS", "ClassT", "ClassU", "ClassV", "ClassW", "ClassX", "ClassY", "ClassZ", "NumA", "NumB", "NumC", "NumD", "NumE", "NumF", "NumG", "NumH", "NumI", "NumJ", "NumK", "NumL", "NumM", "NumN", "NumO", "NumP", "NumQ", "NumR", "NumS", "NumT", "NumU", "NumV", "NumW", "NumX", "NumY", "NumZ", "DateA", "DateB", "DateC", "DateD", "DateE", "DateF", "DateG", "DateH", "DateI", "DateJ", "DateK", "DateL", "DateM", "DateN", "DateO", "DateP", "DateQ", "DateR", "DateS", "DateT", "DateU", "DateV", "DateW", "DateX", "DateY", "DateZ", "DescriptionA", "DescriptionB", "DescriptionC", "DescriptionD", "DescriptionE", "DescriptionF", "DescriptionG", "DescriptionH", "DescriptionI", "DescriptionJ", "DescriptionK", "DescriptionL", "DescriptionM", "DescriptionN", "DescriptionO", "DescriptionP", "DescriptionQ", "DescriptionR", "DescriptionS", "DescriptionT", "DescriptionU", "DescriptionV", "DescriptionW", "DescriptionX", "DescriptionY", "DescriptionZ", "CheckA", "CheckB", "CheckC", "CheckD", "CheckE", "CheckF", "CheckG", "CheckH", "CheckI", "CheckJ", "CheckK", "CheckL", "CheckM", "CheckN", "CheckO", "CheckP", "CheckQ", "CheckR", "CheckS", "CheckT", "CheckU", "CheckV", "CheckW", "CheckX", "CheckY", "CheckZ", "AttachmentsA", "AttachmentsB", "AttachmentsC", "AttachmentsD", "AttachmentsE", "AttachmentsF", "AttachmentsG", "AttachmentsH", "AttachmentsI", "AttachmentsJ", "AttachmentsK", "AttachmentsL", "AttachmentsM", "AttachmentsN", "AttachmentsO", "AttachmentsP", "AttachmentsQ", "AttachmentsR", "AttachmentsS", "AttachmentsT", "AttachmentsU", "AttachmentsV", "AttachmentsW", "AttachmentsX", "AttachmentsY", "AttachmentsZ", "Comments", "Creator", "Updator", "CreatedTime")
  SELECT cur."SiteId", cur."UpdatedTime", cur."ResultId", cur."Ver", cur."Title", cur."Body", cur."Status", cur."Manager", cur."Owner", cur."Locked", cur."ClassA", cur."ClassB", cur."ClassC", cur."ClassD", cur."ClassE", cur."ClassF", cur."ClassG", cur."ClassH", cur."ClassI", cur."ClassJ", cur."ClassK", cur."ClassL", cur."ClassM", cur."ClassN", cur."ClassO", cur."ClassP", cur."ClassQ", cur."ClassR", cur."ClassS", cur."ClassT", cur."ClassU", cur."ClassV", cur."ClassW", cur."ClassX", cur."ClassY", cur."ClassZ", cur."NumA", cur."NumB", cur."NumC", cur."NumD", cur."NumE", cur."NumF", cur."NumG", cur."NumH", cur."NumI", cur."NumJ", cur."NumK", cur."NumL", cur."NumM", cur."NumN", cur."NumO", cur."NumP", cur."NumQ", cur."NumR", cur."NumS", cur."NumT", cur."NumU", cur."NumV", cur."NumW", cur."NumX", cur."NumY", cur."NumZ", cur."DateA", cur."DateB", cur."DateC", cur."DateD", cur."DateE", cur."DateF", cur."DateG", cur."DateH", cur."DateI", cur."DateJ", cur."DateK", cur."DateL", cur."DateM", cur."DateN", cur."DateO", cur."DateP", cur."DateQ", cur."DateR", cur."DateS", cur."DateT", cur."DateU", cur."DateV", cur."DateW", cur."DateX", cur."DateY", cur."DateZ", cur."DescriptionA", cur."DescriptionB", cur."DescriptionC", cur."DescriptionD", cur."DescriptionE", cur."DescriptionF", cur."DescriptionG", cur."DescriptionH", cur."DescriptionI", cur."DescriptionJ", cur."DescriptionK", cur."DescriptionL", cur."DescriptionM", cur."DescriptionN", cur."DescriptionO", cur."DescriptionP", cur."DescriptionQ", cur."DescriptionR", cur."DescriptionS", cur."DescriptionT", cur."DescriptionU", cur."DescriptionV", cur."DescriptionW", cur."DescriptionX", cur."DescriptionY", cur."DescriptionZ", cur."CheckA", cur."CheckB", cur."CheckC", cur."CheckD", cur."CheckE", cur."CheckF", cur."CheckG", cur."CheckH", cur."CheckI", cur."CheckJ", cur."CheckK", cur."CheckL", cur."CheckM", cur."CheckN", cur."CheckO", cur."CheckP", cur."CheckQ", cur."CheckR", cur."CheckS", cur."CheckT", cur."CheckU", cur."CheckV", cur."CheckW", cur."CheckX", cur."CheckY", cur."CheckZ", cur."AttachmentsA", cur."AttachmentsB", cur."AttachmentsC", cur."AttachmentsD", cur."AttachmentsE", cur."AttachmentsF", cur."AttachmentsG", cur."AttachmentsH", cur."AttachmentsI", cur."AttachmentsJ", cur."AttachmentsK", cur."AttachmentsL", cur."AttachmentsM", cur."AttachmentsN", cur."AttachmentsO", cur."AttachmentsP", cur."AttachmentsQ", cur."AttachmentsR", cur."AttachmentsS", cur."AttachmentsT", cur."AttachmentsU", cur."AttachmentsV", cur."AttachmentsW", cur."AttachmentsX", cur."AttachmentsY", cur."AttachmentsZ", cur."Comments", cur."Creator", cur."Updator", cur."CreatedTime" FROM cur WHERE cur.ver_up
), upd AS (
  UPDATE "Results" r
     SET "DateA" = date_trunc('day', @inspected_at),
         "NumA" = COALESCE(@temperature, r."NumA"),
         "Ver" = r."Ver" + CASE WHEN cur.ver_up THEN 1 ELSE 0 END,
         "Updator" = me.user_id,
         "UpdatedTime" = CURRENT_TIMESTAMP
    FROM cur CROSS JOIN me
   WHERE r."ResultId" = cur."ResultId"
  RETURNING r.*
)
UPDATE "Items" i
   SET "Title" = upd."Title",
       "FullText" = concat_ws(' ', '設備台帳', upd."ClassA", upd."Title", upd."ClassB", CASE upd."Status" WHEN 100 THEN '正常' WHEN 200 THEN '要点検' WHEN 300 THEN '故障' WHEN 400 THEN '停止中' ELSE '' END, upd."ClassC", upd."ClassD", upd."DescriptionA", u."Name"),
       "SearchIndexCreatedTime" = (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Tokyo'),
       "Updator" = me.user_id,
       "UpdatedTime" = CURRENT_TIMESTAMP
  FROM upd CROSS JOIN me LEFT JOIN "Users" u ON u."UserId" = me.user_id
 WHERE i."ReferenceId" = upd."ResultId";
