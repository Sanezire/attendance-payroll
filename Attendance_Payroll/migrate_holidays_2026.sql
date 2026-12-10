-- Nationwide holidays for 2026: Proclamation 1006, plus Proclamation 1189 (Eid'l Fitr)
-- and Proclamation 1264 (Eid'l Adha). Safe to run more than once.
-- February 25, 2026 is a special working day, so it is removed from the holidays table.
-- Local (city or province) holidays are not included.

USE `final_attendancepayrollsystem`;

INSERT INTO holidays (holiday_name, holiday_date, holiday_type, is_recurring)
VALUES
  ('New Year''s Day',                 '2026-01-01', 'Regular', 1),
  ('Chinese New Year',                '2026-02-17', 'Special', 0),
  ('Eid''l Fitr',                     '2026-03-20', 'Regular', 0),
  ('Maundy Thursday',                 '2026-04-02', 'Regular', 0),
  ('Good Friday',                     '2026-04-03', 'Regular', 0),
  ('Black Saturday',                  '2026-04-04', 'Special', 0),
  ('Araw ng Kagitingan',              '2026-04-09', 'Regular', 1),
  ('Labor Day',                       '2026-05-01', 'Regular', 1),
  ('Eid''l Adha',                     '2026-05-27', 'Regular', 0),
  ('Independence Day',                '2026-06-12', 'Regular', 1),
  ('Ninoy Aquino Day',                '2026-08-21', 'Special', 1),
  ('National Heroes Day',             '2026-08-31', 'Regular', 0),
  ('All Saints'' Day',                '2026-11-01', 'Special', 1),
  ('All Souls'' Day',                 '2026-11-02', 'Special', 0),
  ('Bonifacio Day',                   '2026-11-30', 'Regular', 1),
  ('Feast of the Immaculate Conception', '2026-12-08', 'Special', 1),
  ('Christmas Eve',                   '2026-12-24', 'Special', 0),
  ('Christmas Day',                   '2026-12-25', 'Regular', 1),
  ('Rizal Day',                       '2026-12-30', 'Regular', 1),
  ('Last Day of the Year',            '2026-12-31', 'Special', 1)
ON DUPLICATE KEY UPDATE
  holiday_name = VALUES(holiday_name),
  holiday_type = VALUES(holiday_type),
  is_recurring = VALUES(is_recurring);

DELETE FROM holidays WHERE holiday_date = '2026-02-25';

SELECT holiday_date, holiday_name, holiday_type
FROM   holidays
WHERE  holiday_date BETWEEN '2026-01-01' AND '2026-12-31'
ORDER  BY holiday_date;
