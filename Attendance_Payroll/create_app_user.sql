-- Dedicated MySQL user for the Attendance & Payroll applications.
-- Run as a MySQL admin (e.g. root) AFTER importing attendance_payroll_database.sql.
-- Change the password below, then use the same user/password in App.config.
--
-- The apps only read and write rows; they never create or alter tables,
-- so this user gets SELECT, INSERT, UPDATE and DELETE and nothing else.

CREATE USER IF NOT EXISTS 'ttp_app'@'localhost' IDENTIFIED BY 'CHANGE_THIS_PASSWORD';

-- Only this database, no global privileges, no GRANT OPTION.
GRANT SELECT, INSERT, UPDATE, DELETE
    ON `final_attendancepayrollsystem`.*
    TO 'ttp_app'@'localhost';

-- If the apps run on a different machine than MySQL, also create the user for
-- that host (replace '%' with a specific host or subnet where possible):
-- CREATE USER IF NOT EXISTS 'ttp_app'@'%' IDENTIFIED BY 'CHANGE_THIS_PASSWORD';
-- GRANT SELECT, INSERT, UPDATE, DELETE ON `final_attendancepayrollsystem`.* TO 'ttp_app'@'%';

FLUSH PRIVILEGES;

-- Verify:
-- SHOW GRANTS FOR 'ttp_app'@'localhost';
