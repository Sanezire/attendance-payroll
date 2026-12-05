ALTER USER 'ttp'@'localhost' IDENTIFIED BY '000000';

GRANT SELECT, INSERT, UPDATE, DELETE
    ON `final_attendancepayrollsystem`.*
    TO 'ttp'@'localhost';

FLUSH PRIVILEGES;

SHOW GRANTS FOR 'ttp'@'localhost';