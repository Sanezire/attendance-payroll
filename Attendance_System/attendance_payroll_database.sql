CREATE DATABASE  IF NOT EXISTS `final_attendancepayrollsystem` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `final_attendancepayrollsystem`;
-- MySQL dump 10.13  Distrib 8.0.41, for Win64 (x86_64)
--
-- Host: localhost    Database: final_attendancepayrollsystem
-- ------------------------------------------------------
-- Server version	8.0.41

/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!50503 SET NAMES utf8 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;

--
-- Table structure for table `activity_logs`
--

DROP TABLE IF EXISTS `activity_logs`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `activity_logs` (
  `activity_id` int NOT NULL AUTO_INCREMENT,
  `user_id` int DEFAULT NULL,
  `employee_id` varchar(10) DEFAULT NULL,
  `activity_type` varchar(50) NOT NULL,
  `description` text NOT NULL,
  `ip_address` varchar(45) DEFAULT NULL,
  `activity_time` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`activity_id`),
  KEY `user_id` (`user_id`),
  KEY `employee_id` (`employee_id`),
  KEY `idx_activity_time` (`activity_time`),
  KEY `idx_activity_type` (`activity_type`),
  CONSTRAINT `activity_logs_ibfk_1` FOREIGN KEY (`user_id`) REFERENCES `system_users` (`user_id`) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT `activity_logs_ibfk_2` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB AUTO_INCREMENT=1816 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `activity_logs`
--

LOCK TABLES `activity_logs` WRITE;
/*!40000 ALTER TABLE `activity_logs` DISABLE KEYS */;
INSERT INTO `activity_logs` VALUES (1809,1,'EMP00001','Settings View','Opened system settings.','127.0.0.1','2026-05-23 07:24:53'),(1810,1,'EMP00001','Settings View','Opened system settings.','127.0.0.1','2026-05-23 07:24:54'),(1811,1,'EMP00001','Theme Changed','Switched to Dark mode.','127.0.0.1','2026-05-23 07:25:48'),(1812,1,'EMP00001','Payroll View','Opened payroll panel.','127.0.0.1','2026-05-23 07:25:49'),(1813,1,'EMP00001','Settings View','Opened system settings.','127.0.0.1','2026-05-23 07:25:54'),(1814,1,'EMP00001','Payroll View','Opened payroll panel.','127.0.0.1','2026-05-23 07:25:56'),(1815,1,'EMP00001','Payroll View','Opened payroll panel.','127.0.0.1','2026-05-23 07:25:58');
/*!40000 ALTER TABLE `activity_logs` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `attendance_logs`
--

DROP TABLE IF EXISTS `attendance_logs`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `attendance_logs` (
  `log_id` bigint NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) NOT NULL,
  `device_id` int NOT NULL,
  `log_type` enum('IN','OUT','BREAK_START','BREAK_END','LATE') NOT NULL,
  `log_time` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `log_date` date GENERATED ALWAYS AS (cast(`log_time` as date)) STORED,
  `verification_method` enum('Biometric','Manual','Card') DEFAULT 'Biometric',
  `confidence_score` decimal(5,2) DEFAULT NULL,
  `location` varchar(255) DEFAULT NULL,
  `notes` text,
  `is_verified` tinyint(1) DEFAULT '1',
  `sync_status` enum('Pending','Synced','Failed') DEFAULT 'Pending',
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`log_id`),
  KEY `idx_employee_date` (`employee_id`,`log_date`),
  KEY `idx_log_time` (`log_time`),
  KEY `idx_device_date` (`device_id`,`log_date`),
  KEY `idx_employee_log_type` (`employee_id`,`log_type`,`log_date`),
  CONSTRAINT `attendance_logs_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`),
  CONSTRAINT `attendance_logs_ibfk_2` FOREIGN KEY (`device_id`) REFERENCES `biometric_devices` (`device_id`)
) ENGINE=InnoDB AUTO_INCREMENT=638 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `attendance_logs`
--

LOCK TABLES `attendance_logs` WRITE;
/*!40000 ALTER TABLE `attendance_logs` DISABLE KEYS */;
INSERT INTO `attendance_logs` (`log_id`, `employee_id`, `device_id`, `log_type`, `log_time`, `verification_method`, `confidence_score`, `location`, `notes`, `is_verified`, `sync_status`, `created_at`) VALUES (10,'EMP00003',1,'IN','2025-12-16 10:46:19','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-16 10:46:18'),(11,'EMP00002',1,'IN','2025-12-16 10:46:33','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-16 10:46:33'),(12,'EMP00002',1,'BREAK_START','2025-12-16 10:46:34','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 10:46:33'),(13,'EMP00002',1,'BREAK_END','2025-12-16 10:46:35','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 10:46:34'),(14,'EMP00002',1,'OUT','2025-12-16 10:46:36','Biometric',NULL,'Main Gate','Overtime: 106 minutes',1,'Synced','2025-12-16 10:46:35'),(103,'EMP00002',1,'IN','2025-12-01 00:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(104,'EMP00002',1,'BREAK_START','2025-12-01 04:00:00','Biometric',96.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(105,'EMP00002',1,'BREAK_END','2025-12-01 05:00:00','Biometric',96.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(106,'EMP00002',1,'OUT','2025-12-01 12:00:00','Biometric',97.00,'Main Entrance','Overtime: 3 hours',1,'Synced','2025-12-16 11:20:47'),(107,'EMP00002',1,'IN','2025-12-02 00:00:00','Biometric',98.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(108,'EMP00002',1,'BREAK_START','2025-12-02 04:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(109,'EMP00002',1,'BREAK_END','2025-12-02 05:00:00','Biometric',96.80,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(110,'EMP00002',1,'OUT','2025-12-02 09:00:00','Biometric',97.20,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(111,'EMP00002',1,'IN','2025-12-03 00:00:00','Biometric',98.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(112,'EMP00002',1,'BREAK_START','2025-12-03 04:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(113,'EMP00002',1,'BREAK_END','2025-12-03 05:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(114,'EMP00002',1,'OUT','2025-12-03 09:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(115,'EMP00002',1,'IN','2025-12-04 00:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(116,'EMP00002',1,'BREAK_START','2025-12-04 04:00:00','Biometric',96.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(117,'EMP00002',1,'BREAK_END','2025-12-04 05:00:00','Biometric',96.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(118,'EMP00002',1,'OUT','2025-12-04 09:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(119,'EMP00002',1,'IN','2025-12-05 00:00:00','Biometric',98.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(120,'EMP00002',1,'BREAK_START','2025-12-05 04:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(121,'EMP00002',1,'BREAK_END','2025-12-05 05:00:00','Biometric',96.80,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(122,'EMP00002',1,'OUT','2025-12-05 09:00:00','Biometric',97.20,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(123,'EMP00002',1,'IN','2025-12-06 00:00:00','Biometric',97.00,'Main Entrance','Saturday - Half day',1,'Synced','2025-12-16 11:20:47'),(124,'EMP00002',1,'OUT','2025-12-06 04:00:00','Biometric',96.50,'Main Entrance','Saturday - Half day',1,'Synced','2025-12-16 11:20:47'),(125,'EMP00002',1,'IN','2025-12-08 00:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(126,'EMP00002',1,'BREAK_START','2025-12-08 04:00:00','Biometric',96.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(127,'EMP00002',1,'BREAK_END','2025-12-08 05:00:00','Biometric',96.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(128,'EMP00002',1,'OUT','2025-12-08 09:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(129,'EMP00002',1,'IN','2025-12-09 00:00:00','Biometric',98.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(130,'EMP00002',1,'BREAK_START','2025-12-09 04:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(131,'EMP00002',1,'BREAK_END','2025-12-09 05:00:00','Biometric',96.80,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(132,'EMP00002',1,'OUT','2025-12-09 09:00:00','Biometric',97.20,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(133,'EMP00002',1,'IN','2025-12-10 00:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(134,'EMP00002',1,'BREAK_START','2025-12-10 04:00:00','Biometric',96.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(135,'EMP00002',1,'BREAK_END','2025-12-10 05:00:00','Biometric',96.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(136,'EMP00002',1,'OUT','2025-12-10 09:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(137,'EMP00002',1,'IN','2025-12-11 00:00:00','Biometric',98.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(138,'EMP00002',1,'BREAK_START','2025-12-11 04:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(139,'EMP00002',1,'BREAK_END','2025-12-11 05:00:00','Biometric',96.80,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(140,'EMP00002',1,'OUT','2025-12-11 09:00:00','Biometric',97.20,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(141,'EMP00002',1,'IN','2025-12-12 00:00:00','Biometric',97.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(142,'EMP00002',1,'BREAK_START','2025-12-12 04:00:00','Biometric',96.50,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(143,'EMP00002',1,'BREAK_END','2025-12-12 05:00:00','Biometric',96.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(144,'EMP00002',1,'OUT','2025-12-12 09:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(145,'EMP00002',1,'IN','2025-12-13 00:00:00','Biometric',96.50,'Main Entrance','Saturday - Half day',1,'Synced','2025-12-16 11:20:47'),(146,'EMP00002',1,'OUT','2025-12-13 04:00:00','Biometric',96.00,'Main Entrance','Saturday - Half day',1,'Synced','2025-12-16 11:20:47'),(147,'EMP00002',1,'IN','2025-12-15 00:00:00','Biometric',98.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(148,'EMP00002',1,'BREAK_START','2025-12-15 04:00:00','Biometric',97.00,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(149,'EMP00002',1,'BREAK_END','2025-12-15 05:00:00','Biometric',96.80,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(150,'EMP00002',1,'OUT','2025-12-15 09:00:00','Biometric',97.20,'Main Entrance',NULL,1,'Synced','2025-12-16 11:20:47'),(151,'EMP00003',1,'IN','2025-12-01 00:01:00','Manual',NULL,'Main Office','',1,'Synced','2025-12-16 12:22:01'),(152,'EMP00003',1,'BREAK_START','2025-12-16 13:34:22','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 13:34:21'),(153,'EMP00003',1,'BREAK_END','2025-12-16 13:34:23','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 13:34:22'),(154,'EMP00003',1,'OUT','2025-12-16 13:34:23','Biometric',NULL,'Main Gate','Overtime: 274 minutes',1,'Synced','2025-12-16 13:34:23'),(155,'EMP00001',1,'IN','2025-12-16 13:38:19','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-16 13:38:19'),(156,'EMP00001',1,'BREAK_START','2025-12-16 13:38:20','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 13:38:20'),(157,'EMP00001',1,'BREAK_END','2025-12-16 13:38:21','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-16 13:38:21'),(158,'EMP00001',1,'OUT','2025-12-16 13:38:22','Biometric',NULL,'Main Gate','Overtime: 278 minutes',1,'Synced','2025-12-16 13:38:21'),(159,'EMP00001',1,'IN','2025-12-17 00:09:47','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 00:09:47'),(160,'EMP00001',1,'BREAK_START','2025-12-17 00:10:09','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 00:10:08'),(161,'EMP00001',1,'BREAK_END','2025-12-17 00:10:10','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 00:10:10'),(162,'EMP00001',1,'OUT','2025-12-17 00:10:11','Biometric',NULL,'Main Gate','Early departure by 529 minutes',1,'Synced','2025-12-17 00:10:10'),(163,'EMP00002',1,'IN','2025-12-17 00:44:46','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-17 00:44:45'),(164,'EMP00003',1,'IN','2025-12-17 00:44:49','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-17 00:44:48'),(165,'EMP00004',1,'IN','2025-12-17 01:08:16','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-17 01:08:15'),(166,'EMP00004',1,'BREAK_START','2025-12-17 01:56:35','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 01:56:34'),(167,'EMP00004',1,'BREAK_END','2025-12-17 01:56:50','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 01:56:49'),(168,'EMP00004',1,'OUT','2025-12-17 01:57:04','Biometric',NULL,'Main Gate','Early departure by 422 minutes',1,'Synced','2025-12-17 01:57:04'),(169,'EMP00005',1,'IN','2025-12-17 04:12:42','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-17 04:12:41'),(170,'EMP00005',1,'BREAK_START','2025-12-17 04:12:44','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 04:12:43'),(171,'EMP00005',1,'BREAK_END','2025-12-17 04:12:45','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 04:12:44'),(172,'EMP00005',1,'OUT','2025-12-17 04:12:47','Biometric',NULL,'Main Gate','Early departure by 287 minutes',1,'Synced','2025-12-17 04:12:46'),(173,'EMP00006',1,'IN','2025-12-17 05:35:20','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-17 05:35:19'),(174,'EMP00006',1,'BREAK_START','2025-12-17 05:35:46','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 05:35:45'),(175,'EMP00006',1,'BREAK_END','2025-12-17 05:36:04','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 05:36:03'),(176,'EMP00006',1,'OUT','2025-12-17 05:36:09','Biometric',NULL,'Main Gate','Early departure by 203 minutes',1,'Synced','2025-12-17 05:36:08'),(177,'EMP00001',1,'IN','2025-12-18 05:41:21','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-18 05:41:20'),(178,'EMP00001',1,'BREAK_START','2025-12-18 05:41:22','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-18 05:41:21'),(179,'EMP00001',1,'BREAK_END','2025-12-18 05:41:23','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-18 05:41:22'),(180,'EMP00001',1,'OUT','2025-12-18 05:41:24','Biometric',NULL,'Main Gate','Early departure by 198 minutes',1,'Synced','2025-12-18 05:41:24'),(181,'EMP00006',1,'IN','2025-12-18 05:41:30','Biometric',NULL,'Main Gate','LATE',1,'Synced','2025-12-18 05:41:29'),(182,'EMP00002',1,'BREAK_START','2025-12-17 05:48:43','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 05:48:42'),(183,'EMP00002',1,'BREAK_END','2025-12-17 05:48:44','Biometric',NULL,'Main Gate','',1,'Synced','2025-12-17 05:48:43'),(184,'EMP00002',1,'OUT','2025-12-17 05:48:45','Biometric',NULL,'Main Gate','Early departure by 191 minutes',1,'Synced','2025-12-17 05:48:44'),(185,'EMP00002',1,'IN','2026-03-11 02:56:08','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-11 02:56:07'),(186,'EMP00003',1,'IN','2026-03-11 02:56:09','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-11 02:56:08'),(187,'EMP00004',1,'IN','2026-03-11 02:56:10','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-11 02:56:10'),(188,'EMP00002',1,'BREAK_START','2026-03-11 02:56:13','Biometric',NULL,'Main Gate','',1,'Synced','2026-03-11 02:56:13'),(193,'EMP00002',1,'IN','2026-03-12 04:53:06','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-12 04:53:05'),(194,'EMP00003',1,'IN','2026-03-12 04:58:04','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-12 04:58:03'),(195,'EMP00005',1,'IN','2026-03-12 04:58:08','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-12 04:58:08'),(196,'EMP00004',1,'IN','2026-03-12 04:58:12','Biometric',NULL,'Main Gate','LATE',1,'Synced','2026-03-12 04:58:11'),(198,'EMP00002',1,'OUT','2026-03-12 12:59:47','Biometric',96.00,NULL,'Auto-scan, quality: 79',1,'Synced','2026-03-12 12:59:47'),(199,'EMP00002',1,'IN','2026-03-12 12:59:53','Biometric',96.00,NULL,'Auto-scan, quality: 97',1,'Synced','2026-03-12 12:59:53'),(200,'EMP00002',1,'OUT','2026-03-12 13:00:01','Biometric',86.00,NULL,'Auto-scan, quality: 94',1,'Synced','2026-03-12 13:00:01'),(201,'EMP00002',1,'IN','2026-03-12 13:00:07','Biometric',92.00,NULL,'Auto-scan, quality: 96',1,'Synced','2026-03-12 13:00:07'),(202,'EMP00002',1,'OUT','2026-03-12 13:00:16','Biometric',95.00,NULL,'Auto-scan, quality: 95',1,'Synced','2026-03-12 13:00:16'),(203,'EMP00002',1,'IN','2026-03-12 13:00:52','Biometric',98.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-12 13:00:52'),(204,'EMP00001',1,'IN','2026-03-12 13:01:00','Biometric',98.00,NULL,'Auto-scan, quality: 83',1,'Synced','2026-03-12 13:01:00'),(205,'EMP00001',1,'OUT','2026-03-12 13:01:05','Biometric',94.00,NULL,'Auto-scan, quality: 87',1,'Synced','2026-03-12 13:01:05'),(206,'EMP00001',1,'IN','2026-03-12 13:01:11','Biometric',93.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-12 13:01:11'),(207,'EMP00001',1,'OUT','2026-03-12 13:01:18','Biometric',89.00,NULL,'Auto-scan, quality: 90',1,'Synced','2026-03-12 13:01:18'),(208,'EMP00002',1,'OUT','2026-03-12 13:04:45','Biometric',97.00,NULL,'Auto-scan, quality: 95',1,'Synced','2026-03-12 13:04:45'),(209,'EMP00002',1,'IN','2026-03-12 13:04:52','Biometric',95.00,NULL,'Auto-scan, quality: 95',1,'Synced','2026-03-12 13:04:52'),(210,'EMP00002',1,'OUT','2026-03-12 13:05:00','Biometric',94.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-12 13:05:00'),(211,'EMP00002',1,'IN','2026-03-12 13:07:54','Biometric',88.00,NULL,'Auto-scan, quality: 77',1,'Synced','2026-03-12 13:07:54'),(212,'EMP00002',1,'OUT','2026-03-12 13:08:00','Biometric',90.00,NULL,'Auto-scan, quality: 91',1,'Synced','2026-03-12 13:08:00'),(213,'EMP00001',1,'IN','2026-03-12 13:09:44','Biometric',91.00,NULL,'Auto-scan, quality: 86',1,'Synced','2026-03-12 13:09:44'),(214,'EMP00002',1,'IN','2026-03-12 13:09:52','Biometric',93.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-12 13:09:52'),(215,'EMP00001',1,'OUT','2026-03-12 13:09:58','Biometric',91.00,NULL,'Auto-scan, quality: 83',1,'Synced','2026-03-12 13:09:58'),(216,'EMP00001',1,'IN','2026-03-12 13:10:04','Biometric',87.00,NULL,'Auto-scan, quality: 89',1,'Synced','2026-03-12 13:10:04'),(217,'EMP00001',1,'OUT','2026-03-12 13:10:11','Biometric',87.00,NULL,'Auto-scan, quality: 79',1,'Synced','2026-03-12 13:10:12'),(218,'EMP00002',1,'OUT','2026-03-12 13:10:17','Biometric',92.00,NULL,'Auto-scan, quality: 97',1,'Synced','2026-03-12 13:10:17'),(219,'EMP00001',1,'IN','2026-03-12 13:10:25','Biometric',88.00,NULL,'Auto-scan, quality: 92',1,'Synced','2026-03-12 13:10:25'),(220,'EMP00001',1,'OUT','2026-03-12 13:10:33','Biometric',88.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-12 13:10:33'),(221,'EMP00001',1,'IN','2026-03-12 13:10:39','Biometric',86.00,NULL,'Auto-scan, quality: 91',1,'Synced','2026-03-12 13:10:39'),(222,'EMP00002',1,'IN','2026-03-12 13:10:47','Biometric',85.00,NULL,'Auto-scan, quality: 73',1,'Synced','2026-03-12 13:10:47'),(223,'EMP00001',1,'OUT','2026-03-12 13:10:55','Biometric',93.00,NULL,'Auto-scan, quality: 74',1,'Synced','2026-03-12 13:10:55'),(224,'EMP00002',1,'OUT','2026-03-12 13:11:04','Biometric',89.00,NULL,'Auto-scan, quality: 86',1,'Synced','2026-03-12 13:11:04'),(225,'EMP00002',1,'IN','2026-03-12 13:11:12','Biometric',91.00,NULL,'Auto-scan, quality: 91',1,'Synced','2026-03-12 13:11:12'),(226,'EMP00002',1,'OUT','2026-03-12 13:11:18','Biometric',94.00,NULL,'Auto-scan, quality: 81',1,'Synced','2026-03-12 13:11:18'),(227,'EMP00002',1,'IN','2026-03-12 13:11:23','Biometric',86.00,NULL,'Auto-scan, quality: 83',1,'Synced','2026-03-12 13:11:23'),(228,'EMP00002',1,'OUT','2026-03-12 13:11:29','Biometric',91.00,NULL,'Auto-scan, quality: 90',1,'Synced','2026-03-12 13:11:29'),(229,'EMP00002',1,'IN','2026-03-12 23:42:16','Manual',NULL,NULL,'try',1,'Synced','2026-03-12 23:42:28'),(230,'EMP00002',1,'OUT','2026-03-13 13:07:15','Biometric',97.00,NULL,'Auto-scan, quality: 78',1,'Synced','2026-03-13 13:07:15'),(231,'EMP00001',1,'IN','2026-03-13 13:07:21','Biometric',94.00,NULL,'Auto-scan, quality: 75',1,'Synced','2026-03-13 13:07:21'),(232,'EMP00002',1,'IN','2026-03-13 13:07:29','Biometric',92.00,NULL,'Auto-scan, quality: 82',1,'Synced','2026-03-13 13:07:29'),(233,'EMP00002',1,'OUT','2026-03-13 13:07:36','Biometric',89.00,NULL,'Auto-scan, quality: 97',1,'Synced','2026-03-13 13:07:36'),(234,'EMP00002',1,'IN','2026-03-13 13:07:43','Biometric',89.00,NULL,'Auto-scan, quality: 95',1,'Synced','2026-03-13 13:07:43'),(235,'EMP00001',1,'OUT','2026-03-13 13:07:50','Biometric',92.00,NULL,'Auto-scan, quality: 94',1,'Synced','2026-03-13 13:07:50'),(236,'EMP00002',1,'OUT','2026-03-13 13:07:57','Biometric',99.00,NULL,'Auto-scan, quality: 84',1,'Synced','2026-03-13 13:07:57'),(237,'EMP00001',1,'IN','2026-03-13 13:08:02','Biometric',96.00,NULL,'Auto-scan, quality: 88',1,'Synced','2026-03-13 13:08:02'),(238,'EMP00002',1,'IN','2026-03-13 13:08:08','Biometric',95.00,NULL,'Auto-scan, quality: 92',1,'Synced','2026-03-13 13:08:08'),(239,'EMP00001',1,'OUT','2026-03-13 13:08:14','Biometric',98.00,NULL,'Auto-scan, quality: 78',1,'Synced','2026-03-13 13:08:14'),(240,'EMP00002',1,'OUT','2026-03-13 13:08:19','Biometric',89.00,NULL,'Auto-scan, quality: 80',1,'Synced','2026-03-13 13:08:19'),(241,'EMP00001',1,'IN','2026-03-13 13:08:26','Biometric',99.00,NULL,'Auto-scan, quality: 93',1,'Synced','2026-03-13 13:08:26'),(242,'EMP00002',1,'IN','2026-03-13 13:10:41','Biometric',97.00,NULL,'Auto-scan, quality: 97',1,'Synced','2026-03-13 13:10:41'),(243,'EMP00002',1,'OUT','2026-03-13 13:10:49','Biometric',94.00,NULL,'Auto-scan, quality: 97',1,'Synced','2026-03-13 13:10:49'),(244,'EMP00002',1,'IN','2026-03-13 13:10:53','Biometric',91.00,NULL,'Auto-scan, quality: 85',1,'Synced','2026-03-13 13:10:53'),(245,'EMP00002',1,'OUT','2026-03-13 13:11:00','Biometric',93.00,NULL,'Auto-scan, quality: 96',1,'Synced','2026-03-13 13:11:00'),(246,'EMP00002',1,'IN','2026-03-13 13:11:07','Biometric',92.00,NULL,'Auto-scan, quality: 83',1,'Synced','2026-03-13 13:11:07'),(247,'EMP00002',1,'OUT','2026-03-13 13:11:54','Biometric',85.00,NULL,'Auto-scan, quality: 78',1,'Synced','2026-03-13 13:11:54'),(248,'EMP00001',1,'OUT','2026-03-13 13:12:03','Biometric',95.00,NULL,'Auto-scan, quality: 90',1,'Synced','2026-03-13 13:12:03'),(249,'EMP00001',1,'IN','2026-03-13 13:12:08','Biometric',92.00,NULL,'Auto-scan, quality: 91',1,'Synced','2026-03-13 13:12:08'),(250,'EMP00001',1,'OUT','2026-03-13 13:12:13','Biometric',89.00,NULL,'Auto-scan, quality: 73',1,'Synced','2026-03-13 13:12:13'),(251,'EMP00001',1,'IN','2026-03-13 13:12:21','Biometric',88.00,NULL,'Auto-scan, quality: 94',1,'Synced','2026-03-13 13:12:21'),(252,'EMP00001',1,'OUT','2026-03-13 13:12:28','Biometric',93.00,NULL,'Auto-scan, quality: 83',1,'Synced','2026-03-13 13:12:28'),(253,'EMP00002',1,'IN','2026-03-13 13:12:36','Biometric',86.00,NULL,'Auto-scan, quality: 75',1,'Synced','2026-03-13 13:12:36'),(254,'EMP00002',1,'OUT','2026-03-13 13:28:01','Biometric',87.00,NULL,'Auto-scan  quality:88  conf:87%',1,'Synced','2026-03-13 13:28:01'),(255,'EMP00001',1,'IN','2026-03-13 13:28:09','Biometric',92.00,NULL,'Auto-scan  quality:78  conf:92%',1,'Synced','2026-03-13 13:28:09'),(256,'EMP00002',1,'IN','2026-03-13 13:28:15','Biometric',92.00,NULL,'Auto-scan  quality:78  conf:92%',1,'Synced','2026-03-13 13:28:15'),(257,'EMP00001',1,'OUT','2026-03-13 13:28:17','Biometric',90.00,NULL,'Auto-scan  quality:75  conf:90%',1,'Synced','2026-03-13 13:28:17'),(258,'EMP00001',1,'IN','2026-03-13 13:28:26','Biometric',94.00,NULL,'Auto-scan  quality:90  conf:94%',1,'Synced','2026-03-13 13:28:26'),(259,'EMP00002',1,'OUT','2026-03-13 13:29:21','Biometric',98.00,NULL,'Auto-scan  quality:81  conf:98%',1,'Synced','2026-03-13 13:29:21'),(260,'EMP00001',1,'OUT','2026-03-13 13:29:24','Biometric',91.00,NULL,'Auto-scan  quality:80  conf:91%',1,'Synced','2026-03-13 13:29:24'),(261,'EMP00002',1,'IN','2026-03-13 13:29:33','Biometric',90.00,NULL,'Auto-scan  quality:87  conf:90%',1,'Synced','2026-03-13 13:29:33'),(262,'EMP00001',1,'IN','2026-03-13 13:29:37','Biometric',91.00,NULL,'Auto-scan  quality:96  conf:91%',1,'Synced','2026-03-13 13:29:37'),(263,'EMP00001',1,'OUT','2026-03-13 13:29:46','Biometric',97.00,NULL,'Auto-scan  quality:74  conf:97%',1,'Synced','2026-03-13 13:29:46'),(264,'EMP00002',1,'OUT','2026-03-13 13:29:51','Biometric',86.00,NULL,'Auto-scan  quality:89  conf:86%',1,'Synced','2026-03-13 13:29:51'),(265,'EMP00001',1,'IN','2026-03-13 13:29:54','Biometric',93.00,NULL,'Auto-scan  quality:97  conf:93%',1,'Synced','2026-03-13 13:29:54'),(269,'EMP00002',1,'IN','2026-03-15 06:25:29','Biometric',100.00,NULL,'Auto-scan  quality:0  conf:100%',1,'Synced','2026-03-15 06:25:29'),(276,'EMP00002',1,'BREAK_START','2026-03-15 06:45:17','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:45:17'),(277,'EMP00002',1,'BREAK_END','2026-03-15 06:45:37','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:45:37'),(278,'EMP00001',1,'IN','2026-03-15 06:56:12','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:56:12'),(279,'EMP00001',1,'BREAK_START','2026-03-15 06:56:21','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:56:21'),(280,'EMP00001',1,'BREAK_END','2026-03-15 06:56:30','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:56:30'),(281,'EMP00001',1,'OUT','2026-03-15 06:56:44','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 06:56:44'),(282,'EMP00002',1,'OUT','2026-03-15 09:11:09','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 09:11:09'),(283,'EMP00003',1,'IN','2026-03-14 00:05:57','Manual',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 09:13:57'),(284,'EMP00003',1,'BREAK_START','2026-03-14 04:26:49','Manual',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 09:26:49'),(285,'EMP00003',1,'BREAK_END','2026-03-14 04:58:00','Manual',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 09:27:00'),(286,'EMP00008',1,'IN','2026-03-15 09:30:27','Biometric',98.70,NULL,'Auto-scan  conf:99%',1,'Synced','2026-03-15 09:30:27'),(288,'EMP00003',1,'OUT','2026-03-14 09:35:21','Manual',99.50,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 09:35:21'),(290,'EMP00004',1,'IN','2026-03-15 10:22:53','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-03-15 10:22:53'),(291,'DEMO-001',1,'IN','2026-01-02 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(292,'DEMO-001',1,'BREAK_START','2026-01-02 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(293,'DEMO-001',1,'BREAK_END','2026-01-02 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(294,'DEMO-001',1,'OUT','2026-01-02 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(295,'DEMO-001',1,'IN','2026-01-03 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(296,'DEMO-001',1,'BREAK_START','2026-01-03 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(297,'DEMO-001',1,'BREAK_END','2026-01-03 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(298,'DEMO-001',1,'OUT','2026-01-03 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(299,'DEMO-001',1,'IN','2026-01-05 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(300,'DEMO-001',1,'BREAK_START','2026-01-05 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(301,'DEMO-001',1,'BREAK_END','2026-01-05 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(302,'DEMO-001',1,'OUT','2026-01-05 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(303,'DEMO-001',1,'IN','2026-01-06 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(304,'DEMO-001',1,'BREAK_START','2026-01-06 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(305,'DEMO-001',1,'BREAK_END','2026-01-06 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(306,'DEMO-001',1,'OUT','2026-01-06 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(307,'DEMO-001',1,'IN','2026-01-07 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(308,'DEMO-001',1,'BREAK_START','2026-01-07 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(309,'DEMO-001',1,'BREAK_END','2026-01-07 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(310,'DEMO-001',1,'OUT','2026-01-07 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(311,'DEMO-001',1,'IN','2026-01-08 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(312,'DEMO-001',1,'BREAK_START','2026-01-08 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(313,'DEMO-001',1,'BREAK_END','2026-01-08 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(314,'DEMO-001',1,'OUT','2026-01-08 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(315,'DEMO-001',1,'IN','2026-01-09 00:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(316,'DEMO-001',1,'BREAK_START','2026-01-09 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(317,'DEMO-001',1,'BREAK_END','2026-01-09 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(318,'DEMO-001',1,'OUT','2026-01-09 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(319,'DEMO-001',1,'IN','2026-01-10 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(320,'DEMO-001',1,'BREAK_START','2026-01-10 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(321,'DEMO-001',1,'BREAK_END','2026-01-10 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(322,'DEMO-001',1,'OUT','2026-01-10 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(323,'DEMO-001',1,'IN','2026-01-12 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(324,'DEMO-001',1,'BREAK_START','2026-01-12 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(325,'DEMO-001',1,'BREAK_END','2026-01-12 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(326,'DEMO-001',1,'OUT','2026-01-12 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(327,'DEMO-001',1,'IN','2026-01-13 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(328,'DEMO-001',1,'BREAK_START','2026-01-13 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(329,'DEMO-001',1,'BREAK_END','2026-01-13 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(330,'DEMO-001',1,'OUT','2026-01-13 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(331,'DEMO-001',1,'IN','2026-01-15 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(332,'DEMO-001',1,'BREAK_START','2026-01-15 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(333,'DEMO-001',1,'BREAK_END','2026-01-15 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(334,'DEMO-001',1,'OUT','2026-01-15 09:13:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(335,'DEMO-001',1,'IN','2026-01-16 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(336,'DEMO-001',1,'BREAK_START','2026-01-16 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(337,'DEMO-001',1,'BREAK_END','2026-01-16 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(338,'DEMO-001',1,'OUT','2026-01-16 09:08:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(339,'DEMO-001',1,'IN','2026-01-17 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(340,'DEMO-001',1,'BREAK_START','2026-01-17 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(341,'DEMO-001',1,'BREAK_END','2026-01-17 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(342,'DEMO-001',1,'OUT','2026-01-17 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(343,'DEMO-001',1,'IN','2026-01-19 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(344,'DEMO-001',1,'BREAK_START','2026-01-19 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(345,'DEMO-001',1,'BREAK_END','2026-01-19 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(346,'DEMO-001',1,'OUT','2026-01-19 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(347,'DEMO-001',1,'IN','2026-01-20 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(348,'DEMO-001',1,'BREAK_START','2026-01-20 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(349,'DEMO-001',1,'BREAK_END','2026-01-20 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(350,'DEMO-001',1,'OUT','2026-01-20 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(351,'DEMO-001',1,'IN','2026-01-21 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(352,'DEMO-001',1,'BREAK_START','2026-01-21 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(353,'DEMO-001',1,'BREAK_END','2026-01-21 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(354,'DEMO-001',1,'OUT','2026-01-21 09:01:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(355,'DEMO-001',1,'IN','2026-01-22 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(356,'DEMO-001',1,'BREAK_START','2026-01-22 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(357,'DEMO-001',1,'BREAK_END','2026-01-22 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(358,'DEMO-001',1,'OUT','2026-01-22 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(359,'DEMO-001',1,'IN','2026-01-23 00:08:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(360,'DEMO-001',1,'BREAK_START','2026-01-23 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(361,'DEMO-001',1,'BREAK_END','2026-01-23 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(362,'DEMO-001',1,'OUT','2026-01-23 09:11:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(363,'DEMO-001',1,'IN','2026-01-24 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(364,'DEMO-001',1,'BREAK_START','2026-01-24 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(365,'DEMO-001',1,'BREAK_END','2026-01-24 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(366,'DEMO-001',1,'OUT','2026-01-24 09:14:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(367,'DEMO-001',1,'IN','2026-01-26 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(368,'DEMO-001',1,'BREAK_START','2026-01-26 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(369,'DEMO-001',1,'BREAK_END','2026-01-26 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(370,'DEMO-001',1,'OUT','2026-01-26 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(371,'DEMO-001',1,'IN','2026-01-27 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(372,'DEMO-001',1,'BREAK_START','2026-01-27 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(373,'DEMO-001',1,'BREAK_END','2026-01-27 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(374,'DEMO-001',1,'OUT','2026-01-27 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(375,'DEMO-001',1,'IN','2026-01-29 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(376,'DEMO-001',1,'BREAK_START','2026-01-29 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(377,'DEMO-001',1,'BREAK_END','2026-01-29 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(378,'DEMO-001',1,'OUT','2026-01-29 09:01:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(379,'DEMO-001',1,'IN','2026-01-30 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(380,'DEMO-001',1,'BREAK_START','2026-01-30 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(381,'DEMO-001',1,'BREAK_END','2026-01-30 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(382,'DEMO-001',1,'OUT','2026-01-30 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(383,'DEMO-001',1,'IN','2026-01-31 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(384,'DEMO-001',1,'BREAK_START','2026-01-31 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(385,'DEMO-001',1,'BREAK_END','2026-01-31 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(386,'DEMO-001',1,'OUT','2026-01-31 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(387,'DEMO-001',1,'IN','2026-02-02 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(388,'DEMO-001',1,'BREAK_START','2026-02-02 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(389,'DEMO-001',1,'BREAK_END','2026-02-02 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(390,'DEMO-001',1,'OUT','2026-02-02 09:08:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(391,'DEMO-001',1,'IN','2026-02-03 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(392,'DEMO-001',1,'BREAK_START','2026-02-03 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(393,'DEMO-001',1,'BREAK_END','2026-02-03 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(394,'DEMO-001',1,'OUT','2026-02-03 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(395,'DEMO-001',1,'IN','2026-02-05 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(396,'DEMO-001',1,'BREAK_START','2026-02-05 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(397,'DEMO-001',1,'BREAK_END','2026-02-05 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(398,'DEMO-001',1,'OUT','2026-02-05 09:09:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(399,'DEMO-001',1,'IN','2026-02-06 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(400,'DEMO-001',1,'BREAK_START','2026-02-06 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(401,'DEMO-001',1,'BREAK_END','2026-02-06 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(402,'DEMO-001',1,'OUT','2026-02-06 09:13:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(403,'DEMO-001',1,'IN','2026-02-07 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(404,'DEMO-001',1,'BREAK_START','2026-02-07 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(405,'DEMO-001',1,'BREAK_END','2026-02-07 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(406,'DEMO-001',1,'OUT','2026-02-07 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(407,'DEMO-001',1,'IN','2026-02-09 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(408,'DEMO-001',1,'BREAK_START','2026-02-09 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(409,'DEMO-001',1,'BREAK_END','2026-02-09 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(410,'DEMO-001',1,'OUT','2026-02-09 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(411,'DEMO-001',1,'IN','2026-02-10 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(412,'DEMO-001',1,'BREAK_START','2026-02-10 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(413,'DEMO-001',1,'BREAK_END','2026-02-10 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(414,'DEMO-001',1,'OUT','2026-02-10 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(415,'DEMO-001',1,'IN','2026-02-11 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(416,'DEMO-001',1,'BREAK_START','2026-02-11 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(417,'DEMO-001',1,'BREAK_END','2026-02-11 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(418,'DEMO-001',1,'OUT','2026-02-11 09:08:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(419,'DEMO-001',1,'IN','2026-02-12 00:22:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(420,'DEMO-001',1,'BREAK_START','2026-02-12 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(421,'DEMO-001',1,'BREAK_END','2026-02-12 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(422,'DEMO-001',1,'OUT','2026-02-12 09:05:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(423,'DEMO-001',1,'IN','2026-02-13 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(424,'DEMO-001',1,'BREAK_START','2026-02-13 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(425,'DEMO-001',1,'BREAK_END','2026-02-13 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(426,'DEMO-001',1,'OUT','2026-02-13 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(427,'DEMO-001',1,'IN','2026-02-14 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(428,'DEMO-001',1,'BREAK_START','2026-02-14 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(429,'DEMO-001',1,'BREAK_END','2026-02-14 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(430,'DEMO-001',1,'OUT','2026-02-14 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(431,'DEMO-001',1,'IN','2026-02-16 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(432,'DEMO-001',1,'BREAK_START','2026-02-16 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(433,'DEMO-001',1,'BREAK_END','2026-02-16 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(434,'DEMO-001',1,'OUT','2026-02-16 09:01:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(435,'DEMO-001',1,'IN','2026-02-17 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(436,'DEMO-001',1,'BREAK_START','2026-02-17 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(437,'DEMO-001',1,'BREAK_END','2026-02-17 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(438,'DEMO-001',1,'OUT','2026-02-17 09:05:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(439,'DEMO-001',1,'IN','2026-02-18 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(440,'DEMO-001',1,'BREAK_START','2026-02-18 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(441,'DEMO-001',1,'BREAK_END','2026-02-18 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(442,'DEMO-001',1,'OUT','2026-02-18 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(443,'DEMO-001',1,'IN','2026-02-21 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(444,'DEMO-001',1,'BREAK_START','2026-02-21 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(445,'DEMO-001',1,'BREAK_END','2026-02-21 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(446,'DEMO-001',1,'OUT','2026-02-21 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(447,'DEMO-001',1,'IN','2026-02-23 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(448,'DEMO-001',1,'BREAK_START','2026-02-23 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(449,'DEMO-001',1,'BREAK_END','2026-02-23 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(450,'DEMO-001',1,'OUT','2026-02-23 09:07:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(451,'DEMO-001',1,'IN','2026-02-24 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(452,'DEMO-001',1,'BREAK_START','2026-02-24 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(453,'DEMO-001',1,'BREAK_END','2026-02-24 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(454,'DEMO-001',1,'OUT','2026-02-24 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(455,'DEMO-001',1,'IN','2026-02-26 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(456,'DEMO-001',1,'BREAK_START','2026-02-26 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(457,'DEMO-001',1,'BREAK_END','2026-02-26 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(458,'DEMO-001',1,'OUT','2026-02-26 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(459,'DEMO-001',1,'IN','2026-02-27 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(460,'DEMO-001',1,'BREAK_START','2026-02-27 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(461,'DEMO-001',1,'BREAK_END','2026-02-27 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(462,'DEMO-001',1,'OUT','2026-02-27 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(463,'DEMO-001',1,'IN','2026-02-28 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(464,'DEMO-001',1,'BREAK_START','2026-02-28 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(465,'DEMO-001',1,'BREAK_END','2026-02-28 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(466,'DEMO-001',1,'OUT','2026-02-28 09:14:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(467,'DEMO-001',1,'IN','2026-03-02 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(468,'DEMO-001',1,'BREAK_START','2026-03-02 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(469,'DEMO-001',1,'BREAK_END','2026-03-02 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(470,'DEMO-001',1,'OUT','2026-03-02 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(471,'DEMO-001',1,'IN','2026-03-03 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(472,'DEMO-001',1,'BREAK_START','2026-03-03 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(473,'DEMO-001',1,'BREAK_END','2026-03-03 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(474,'DEMO-001',1,'OUT','2026-03-03 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(475,'DEMO-001',1,'IN','2026-03-04 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(476,'DEMO-001',1,'BREAK_START','2026-03-04 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(477,'DEMO-001',1,'BREAK_END','2026-03-04 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(478,'DEMO-001',1,'OUT','2026-03-04 09:09:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(479,'DEMO-001',1,'IN','2026-03-06 00:11:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(480,'DEMO-001',1,'BREAK_START','2026-03-06 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(481,'DEMO-001',1,'BREAK_END','2026-03-06 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(482,'DEMO-001',1,'OUT','2026-03-06 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(483,'DEMO-001',1,'IN','2026-03-07 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(484,'DEMO-001',1,'BREAK_START','2026-03-07 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(485,'DEMO-001',1,'BREAK_END','2026-03-07 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(486,'DEMO-001',1,'OUT','2026-03-07 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(487,'DEMO-001',1,'IN','2026-03-09 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(488,'DEMO-001',1,'BREAK_START','2026-03-09 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(489,'DEMO-001',1,'BREAK_END','2026-03-09 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(490,'DEMO-001',1,'OUT','2026-03-09 09:07:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(491,'DEMO-001',1,'IN','2026-03-10 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(492,'DEMO-001',1,'BREAK_START','2026-03-10 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(493,'DEMO-001',1,'BREAK_END','2026-03-10 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(494,'DEMO-001',1,'OUT','2026-03-10 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(495,'DEMO-001',1,'IN','2026-03-11 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(496,'DEMO-001',1,'BREAK_START','2026-03-11 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(497,'DEMO-001',1,'BREAK_END','2026-03-11 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(498,'DEMO-001',1,'OUT','2026-03-11 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(499,'DEMO-001',1,'IN','2026-03-12 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(500,'DEMO-001',1,'BREAK_START','2026-03-12 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(501,'DEMO-001',1,'BREAK_END','2026-03-12 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(502,'DEMO-001',1,'OUT','2026-03-12 09:04:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(503,'DEMO-001',1,'IN','2026-03-13 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(504,'DEMO-001',1,'BREAK_START','2026-03-13 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(505,'DEMO-001',1,'BREAK_END','2026-03-13 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(506,'DEMO-001',1,'OUT','2026-03-13 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(507,'DEMO-001',1,'IN','2026-03-14 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(508,'DEMO-001',1,'BREAK_START','2026-03-14 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(509,'DEMO-001',1,'BREAK_END','2026-03-14 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(510,'DEMO-001',1,'OUT','2026-03-14 09:14:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(511,'DEMO-002',1,'IN','2026-01-02 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(512,'DEMO-002',1,'BREAK_START','2026-01-02 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(513,'DEMO-002',1,'BREAK_END','2026-01-02 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(514,'DEMO-002',1,'OUT','2026-01-02 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(515,'DEMO-002',1,'IN','2026-01-03 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(516,'DEMO-002',1,'BREAK_START','2026-01-03 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(517,'DEMO-002',1,'BREAK_END','2026-01-03 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(518,'DEMO-002',1,'OUT','2026-01-03 09:13:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(519,'DEMO-002',1,'IN','2026-01-05 00:35:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(520,'DEMO-002',1,'BREAK_START','2026-01-05 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(521,'DEMO-002',1,'BREAK_END','2026-01-05 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(522,'DEMO-002',1,'OUT','2026-01-05 09:01:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(523,'DEMO-002',1,'IN','2026-01-09 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(524,'DEMO-002',1,'BREAK_START','2026-01-09 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(525,'DEMO-002',1,'BREAK_END','2026-01-09 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(526,'DEMO-002',1,'OUT','2026-01-09 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(527,'DEMO-002',1,'IN','2026-01-10 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(528,'DEMO-002',1,'BREAK_START','2026-01-10 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(529,'DEMO-002',1,'BREAK_END','2026-01-10 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(530,'DEMO-002',1,'OUT','2026-01-10 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(531,'DEMO-002',1,'IN','2026-01-14 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(532,'DEMO-002',1,'BREAK_START','2026-01-14 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(533,'DEMO-002',1,'BREAK_END','2026-01-14 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(534,'DEMO-002',1,'OUT','2026-01-14 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(535,'DEMO-002',1,'IN','2026-01-15 00:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(536,'DEMO-002',1,'BREAK_START','2026-01-15 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(537,'DEMO-002',1,'BREAK_END','2026-01-15 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(538,'DEMO-002',1,'OUT','2026-01-15 09:04:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(539,'DEMO-002',1,'IN','2026-01-16 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(540,'DEMO-002',1,'BREAK_START','2026-01-16 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(541,'DEMO-002',1,'BREAK_END','2026-01-16 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(542,'DEMO-002',1,'OUT','2026-01-16 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(543,'DEMO-002',1,'IN','2026-01-17 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(544,'DEMO-002',1,'BREAK_START','2026-01-17 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(545,'DEMO-002',1,'BREAK_END','2026-01-17 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(546,'DEMO-002',1,'OUT','2026-01-17 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(547,'DEMO-002',1,'IN','2026-01-22 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(548,'DEMO-002',1,'BREAK_START','2026-01-22 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(549,'DEMO-002',1,'BREAK_END','2026-01-22 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(550,'DEMO-002',1,'OUT','2026-01-22 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(551,'DEMO-002',1,'IN','2026-01-23 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(552,'DEMO-002',1,'BREAK_START','2026-01-23 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(553,'DEMO-002',1,'BREAK_END','2026-01-23 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(554,'DEMO-002',1,'OUT','2026-01-23 09:07:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(555,'DEMO-002',1,'IN','2026-01-24 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(556,'DEMO-002',1,'BREAK_START','2026-01-24 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(557,'DEMO-002',1,'BREAK_END','2026-01-24 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(558,'DEMO-002',1,'OUT','2026-01-24 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(559,'DEMO-002',1,'IN','2026-01-31 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(560,'DEMO-002',1,'BREAK_START','2026-01-31 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(561,'DEMO-002',1,'BREAK_END','2026-01-31 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(562,'DEMO-002',1,'OUT','2026-01-31 09:09:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(563,'DEMO-002',1,'IN','2026-02-04 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(564,'DEMO-002',1,'BREAK_START','2026-02-04 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(565,'DEMO-002',1,'BREAK_END','2026-02-04 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(566,'DEMO-002',1,'OUT','2026-02-04 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(567,'DEMO-002',1,'IN','2026-02-05 00:45:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(568,'DEMO-002',1,'BREAK_START','2026-02-05 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(569,'DEMO-002',1,'BREAK_END','2026-02-05 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(570,'DEMO-002',1,'OUT','2026-02-05 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(571,'DEMO-002',1,'IN','2026-02-06 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(572,'DEMO-002',1,'BREAK_START','2026-02-06 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(573,'DEMO-002',1,'BREAK_END','2026-02-06 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(574,'DEMO-002',1,'OUT','2026-02-06 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(575,'DEMO-002',1,'IN','2026-02-07 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(576,'DEMO-002',1,'BREAK_START','2026-02-07 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(577,'DEMO-002',1,'BREAK_END','2026-02-07 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(578,'DEMO-002',1,'OUT','2026-02-07 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(579,'DEMO-002',1,'IN','2026-02-12 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(580,'DEMO-002',1,'BREAK_START','2026-02-12 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(581,'DEMO-002',1,'BREAK_END','2026-02-12 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(582,'DEMO-002',1,'OUT','2026-02-12 09:06:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(583,'DEMO-002',1,'IN','2026-02-13 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(584,'DEMO-002',1,'BREAK_START','2026-02-13 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(585,'DEMO-002',1,'BREAK_END','2026-02-13 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(586,'DEMO-002',1,'OUT','2026-02-13 09:01:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(587,'DEMO-002',1,'IN','2026-02-14 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(588,'DEMO-002',1,'BREAK_START','2026-02-14 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(589,'DEMO-002',1,'BREAK_END','2026-02-14 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(590,'DEMO-002',1,'OUT','2026-02-14 09:03:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(591,'DEMO-002',1,'IN','2026-02-19 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(592,'DEMO-002',1,'BREAK_START','2026-02-19 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(593,'DEMO-002',1,'BREAK_END','2026-02-19 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(594,'DEMO-002',1,'OUT','2026-02-19 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(595,'DEMO-002',1,'IN','2026-02-20 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(596,'DEMO-002',1,'BREAK_START','2026-02-20 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(597,'DEMO-002',1,'BREAK_END','2026-02-20 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(598,'DEMO-002',1,'OUT','2026-02-20 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(599,'DEMO-002',1,'IN','2026-02-21 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(600,'DEMO-002',1,'BREAK_START','2026-02-21 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(601,'DEMO-002',1,'BREAK_END','2026-02-21 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(602,'DEMO-002',1,'OUT','2026-02-21 09:14:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(603,'DEMO-002',1,'IN','2026-03-04 00:20:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(604,'DEMO-002',1,'BREAK_START','2026-03-04 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(605,'DEMO-002',1,'BREAK_END','2026-03-04 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(606,'DEMO-002',1,'OUT','2026-03-04 09:15:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(607,'DEMO-002',1,'IN','2026-03-05 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(608,'DEMO-002',1,'BREAK_START','2026-03-05 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(609,'DEMO-002',1,'BREAK_END','2026-03-05 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(610,'DEMO-002',1,'OUT','2026-03-05 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(611,'DEMO-002',1,'IN','2026-03-06 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(612,'DEMO-002',1,'BREAK_START','2026-03-06 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(613,'DEMO-002',1,'BREAK_END','2026-03-06 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(614,'DEMO-002',1,'OUT','2026-03-06 09:12:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(615,'DEMO-002',1,'IN','2026-03-07 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(616,'DEMO-002',1,'BREAK_START','2026-03-07 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(617,'DEMO-002',1,'BREAK_END','2026-03-07 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(618,'DEMO-002',1,'OUT','2026-03-07 09:02:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(619,'DEMO-002',1,'IN','2026-03-13 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(620,'DEMO-002',1,'BREAK_START','2026-03-13 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(621,'DEMO-002',1,'BREAK_END','2026-03-13 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(622,'DEMO-002',1,'OUT','2026-03-13 09:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(623,'DEMO-002',1,'IN','2026-03-14 00:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(624,'DEMO-002',1,'BREAK_START','2026-03-14 04:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(625,'DEMO-002',1,'BREAK_END','2026-03-14 05:00:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(626,'DEMO-002',1,'OUT','2026-03-14 09:09:00','Biometric',95.00,NULL,NULL,1,'Synced','2026-03-15 10:27:00'),(627,'EMP00003',1,'IN','2026-03-13 00:32:18','Manual',NULL,NULL,NULL,1,'Synced','2026-03-15 12:32:38'),(628,'EMP00003',1,'BREAK_START','2026-03-13 04:32:49','Manual',NULL,NULL,NULL,1,'Synced','2026-03-15 12:33:03'),(629,'EMP00003',1,'BREAK_END','2026-03-13 05:01:49','Manual',NULL,NULL,NULL,1,'Synced','2026-03-15 12:34:07'),(630,'EMP00003',1,'OUT','2026-03-13 09:34:10','Manual',NULL,NULL,NULL,1,'Synced','2026-03-15 12:34:26'),(635,'EMP00001',1,'IN','2026-05-23 03:24:39','Biometric',80.00,NULL,'Auto-scan  conf:80%',1,'Synced','2026-05-23 03:24:39'),(636,'EMP00001',1,'BREAK_START','2026-05-23 03:24:55','Biometric',100.00,NULL,'Auto-scan  conf:100%',1,'Synced','2026-05-23 03:24:55'),(637,'EMP00002',1,'IN','2026-05-23 04:08:57','Biometric',49.90,NULL,'Auto-scan  conf:50%',1,'Synced','2026-05-23 04:08:57');
/*!40000 ALTER TABLE `attendance_logs` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `attendance_summary`
--

DROP TABLE IF EXISTS `attendance_summary`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `attendance_summary` (
  `summary_id` bigint NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) NOT NULL,
  `period_id` int NOT NULL,
  `total_working_days` int DEFAULT '0',
  `days_present` int DEFAULT '0',
  `days_absent` int DEFAULT '0',
  `late_minutes` int DEFAULT '0',
  `early_departure_minutes` int DEFAULT '0',
  `overtime_minutes` int DEFAULT '0',
  `regular_hours` decimal(8,2) DEFAULT '0.00',
  `overtime_hours` decimal(8,2) DEFAULT '0.00',
  `leave_days` decimal(5,2) DEFAULT '0.00',
  `holidays` int DEFAULT '0',
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`summary_id`),
  UNIQUE KEY `uq_emp_period` (`employee_id`,`period_id`),
  KEY `idx_period_summary` (`period_id`,`employee_id`),
  CONSTRAINT `attendance_summary_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`),
  CONSTRAINT `attendance_summary_ibfk_2` FOREIGN KEY (`period_id`) REFERENCES `payroll_periods` (`period_id`)
) ENGINE=InnoDB AUTO_INCREMENT=89 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `attendance_summary`
--

LOCK TABLES `attendance_summary` WRITE;
/*!40000 ALTER TABLE `attendance_summary` DISABLE KEYS */;
INSERT INTO `attendance_summary` VALUES (1,'EMP00001',3,13,0,13,0,0,0,0.00,0.00,0.00,0,'2025-12-16 10:10:57','2026-03-15 10:18:23'),(2,'EMP00002',3,13,13,0,0,600,180,94.00,3.00,0.00,0,'2025-12-16 10:10:57','2026-03-15 12:36:23'),(3,'EMP00001',4,11,3,8,1139,727,0,0.00,0.00,0.00,2,'2025-12-16 10:32:22','2026-03-15 10:21:22'),(4,'EMP00002',4,11,2,9,670,191,0,5.05,0.00,0.00,2,'2025-12-16 10:32:22','2026-03-15 12:36:20'),(5,'EMP00003',4,8,1,7,636,0,0,2.80,0.00,3.00,2,'2025-12-16 10:45:22','2026-03-15 12:31:51'),(6,'EMP00003',3,13,0,13,0,0,0,0.00,0.00,0.00,0,'2025-12-16 12:22:46','2026-03-15 12:31:29'),(7,'EMP00004',4,11,1,10,58,422,0,0.80,0.00,0.00,2,'2025-12-16 12:33:26','2026-03-15 12:31:17'),(8,'EMP00004',3,13,0,13,0,0,0,0.00,0.00,0.00,0,'2025-12-16 12:49:03','2026-03-15 12:31:12'),(17,'EMP00005',4,9,0,9,0,0,0,0.00,0.00,0.00,0,'2025-12-17 04:11:52','2025-12-17 04:11:52'),(18,'EMP00006',4,9,1,8,335,480,0,0.00,0.00,0.00,0,'2025-12-17 05:37:11','2025-12-17 05:37:11'),(19,'EMP00001',10,7,2,5,331,727,0,0.00,0.00,0.00,0,'2025-12-17 05:47:45','2026-03-15 10:17:16'),(20,'EMP00002',10,7,1,6,34,191,0,5.05,0.00,0.00,0,'2025-12-17 05:47:45','2026-03-15 12:36:07'),(21,'EMP00003',10,4,0,4,0,0,0,0.00,0.00,3.00,0,'2025-12-17 05:47:45','2026-03-15 12:31:57'),(22,'EMP00004',10,7,1,6,58,422,0,0.80,0.00,0.00,0,'2025-12-17 05:47:45','2026-03-15 12:31:21'),(23,'EMP00005',10,6,1,5,252,480,0,0.00,0.00,0.00,0,'2025-12-17 05:47:45','2025-12-17 05:47:45'),(27,'EMP00008',10,7,0,7,0,0,0,0.00,0.00,0.00,0,'2026-03-15 10:17:21','2026-03-15 10:17:21'),(32,'DEMO-001',903,12,11,1,1,0,0,88.00,0.00,0.00,0,'2026-03-15 10:27:20','2026-05-23 07:04:11'),(33,'DEMO-002',903,12,6,6,10,0,0,47.92,0.00,0.00,0,'2026-03-15 10:27:26','2026-05-23 07:24:21'),(38,'EMP00001',903,12,2,10,1548,0,0,0.00,0.00,0.00,0,'2026-03-15 10:39:19','2026-05-23 04:09:39'),(43,'EMP00007',903,12,0,12,0,0,0,0.00,0.00,0.00,0,'2026-03-15 10:41:01','2026-05-23 07:23:36'),(45,'EMP00008',903,12,0,12,0,0,0,0.00,0.00,0.00,0,'2026-03-15 10:41:11','2026-03-15 10:41:11'),(46,'EMP00003',903,12,2,10,22,0,90,16.00,1.50,0.00,0,'2026-03-15 10:41:44','2026-03-15 12:35:31'),(51,'EMP00004',903,12,0,12,0,0,0,0.00,0.00,0.00,0,'2026-03-15 10:43:44','2026-03-15 12:31:06'),(52,'EMP00001',902,23,0,23,0,0,0,0.00,0.00,0.00,1,'2026-03-15 10:44:02','2026-03-15 10:44:02'),(53,'DEMO-001',902,23,20,3,12,0,0,159.72,0.00,0.00,1,'2026-03-15 10:44:15','2026-03-15 10:44:15'),(55,'DEMO-001',3,13,0,13,0,0,0,0.00,0.00,0.00,0,'2026-03-15 10:46:28','2026-03-15 10:46:28'),(56,'DEMO-001',4,11,0,11,0,0,0,0.00,0.00,0.00,2,'2026-03-15 10:46:32','2026-03-15 10:46:32'),(69,'EMP00003',901,26,0,26,0,0,0,0.00,0.00,0.00,1,'2026-03-15 12:32:00','2026-03-15 12:32:00'),(70,'EMP00003',902,23,0,23,0,0,0,0.00,0.00,0.00,1,'2026-03-15 12:32:03','2026-03-15 12:32:03'),(75,'EMP00002',903,12,2,10,283,0,287,15.30,4.78,0.00,0,'2026-03-15 12:35:49','2026-03-15 12:35:49'),(76,'EMP00002',901,26,0,26,0,0,0,0.00,0.00,0.00,1,'2026-03-15 12:36:00','2026-03-15 12:36:00');
/*!40000 ALTER TABLE `attendance_summary` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `biometric_devices`
--

DROP TABLE IF EXISTS `biometric_devices`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `biometric_devices` (
  `device_id` int NOT NULL AUTO_INCREMENT,
  `device_name` varchar(255) NOT NULL,
  `device_model` varchar(100) DEFAULT NULL,
  `device_serial` varchar(100) NOT NULL,
  `device_type` enum('Fingerprint','Face','Iris','Palm','Multi-modal') DEFAULT 'Fingerprint',
  `location` varchar(255) DEFAULT 'Purok 27 Block 3 Libby Road, Puan Talomo District, Davao City',
  `is_online` tinyint(1) DEFAULT '0',
  `last_sync` timestamp NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`device_id`),
  UNIQUE KEY `device_serial` (`device_serial`),
  KEY `idx_device` (`device_id`),
  KEY `idx_device_serial` (`device_serial`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `biometric_devices`
--

LOCK TABLES `biometric_devices` WRITE;
/*!40000 ALTER TABLE `biometric_devices` DISABLE KEYS */;
INSERT INTO `biometric_devices` VALUES (1,'Main Entrance Scanner','DigitalPersona 4500','DP-4500-001','Fingerprint','Main Entrance',0,'2026-05-23 04:10:28','2025-12-16 10:05:22','2026-05-23 04:10:28'),(2,'Back Office Scanner','DigitalPersona 4500','DP-4500-002','Fingerprint','HR Office',1,NULL,'2025-12-16 10:05:22','2025-12-16 10:05:22');
/*!40000 ALTER TABLE `biometric_devices` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `biometric_templates`
--

DROP TABLE IF EXISTS `biometric_templates`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `biometric_templates` (
  `biometric_id` int NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) NOT NULL,
  `template_type` enum('Fingerprint','Face','Iris','Palm') DEFAULT 'Fingerprint',
  `template_data` longblob NOT NULL,
  `template_version` varchar(50) DEFAULT NULL,
  `quality_score` int DEFAULT NULL,
  `registered_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `last_used` timestamp NULL DEFAULT NULL,
  `is_active` tinyint(1) DEFAULT '1',
  PRIMARY KEY (`biometric_id`),
  UNIQUE KEY `employee_id` (`employee_id`),
  KEY `idx_employee_biometric` (`employee_id`),
  KEY `idx_template_type` (`template_type`),
  CONSTRAINT `biometric_templates_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`) ON DELETE CASCADE
) ENGINE=InnoDB AUTO_INCREMENT=15 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `biometric_templates`
--

LOCK TABLES `biometric_templates` WRITE;
/*!40000 ALTER TABLE `biometric_templates` DISABLE KEYS */;
INSERT INTO `biometric_templates` VALUES (1,'EMP00002','Fingerprint',_binary 'FMR\0 20\0∏\03˛ˇ\0\0Ù&\0\0\0VD@ó∑åd@v’ádÄYôÄd@ÜqdA\0Û_]@t°É]@\—∞ \\@Ω≤\'YÄ|\0\ŸWAvOR@ÚØzRÅ*\‚ÑRÅ–ÅQÅMàñQ@ç\‚çQÄ\ËÑPÄ\·qO@\È/N@π\’1M@\ﬁÙ L@¸\0\ËKÅ}%õHÅ/*¢HA_£GA/´FÅ@qõEÅ\'uëCAf%FAÅ\0¿\0AA;®AA@°@Ä=\'@Ä\≈\—@ÅnK?Ä\ÌZg?Å1\0\◊Z>@\Ì\0w>AAzí>Ä¸\0¿g=ÄIØ{=ÅUE<=@≥Ò8=Ag¢<Aq#è<ÅdKA<Ä:Ax;Å6ß;ARû;Åg\0˝H:A9ö:ApKú:A\"\ÌÅ9Åu\0\ÊF8@¨Ù78Å}8Ålë7A27ÄGày7ÅJxô6AäO6ÅZPF6>\‡15\0\≈\Á24*^3\0F 2\0=\0¯\"2Hlõ1#\0¿\\/\0\0','1.0',90,'2026-03-15 06:24:55',NULL,1),(3,'EMP00001','Fingerprint',_binary 'FMR\0 20\0∏\03˛ˇ\0\0Ù&\0\0\0VDÄwMád@\‹øád@Ω¶1bÄ˙⁄çaÄ7\0∏_@\„\0Ÿô[@\Î´âXÄ\Â\0æDWÄYa{WÄw∑zWÄ\ ñU@]\0°TAÃêTA\ZfîTÄ±kåSÄy\0ü©QAR\0\‹?QÄêCåQ@ìîPÅ\Z\0KûP@o\0¬•PÄ\ËFêO@X\«tNÄO,áMA\0ΩûLÄ¶îáLÄ`Ç$LÄhdJÄ§åÉJAW\0ÛñIÄΩ4êI@0>+G@AU%D@ÛÒãDÄhèzBÄ≥\’+A@B\"~AÄNfs@@b\"ç@ÄTáu@Äb-á?@ªµÜ?@Q\0\Êß?ÄTss>@Vkt=@løy<A\‚ë<Af4ï;@T\0˜†:@Ü˘{:@Fü8Å⁄ç8Ä\0\Â8Ä\Ëå37@NÒw7@|\0]©7@n6\0Y\Âu4\0Æ\0(3\0≥åç2\00á2Zz?1\02\Ãq1\0\0\÷g1\0.∞t0l<î/x%õ-\0\Z\0Û,\0\0','1.0',90,'2026-03-15 06:23:35',NULL,1),(8,'EMP00003','Fingerprint',_binary 'FMR\0 20\0X\03˛ˇ\0\0Ù&\0\0\0V4@2{WÄ\‹ÉW@\ÃÇ|UÄ\—2ÅTÄ\Ã\0ﬁÖS@Ü\0:uNÄ¶z#MÄéètM@ãX(K@8\0∏~J@7†#JÄyp\'H@ì\0)nGÄmó!G@m\›mF@eΩE@Qó#DÄ\Ì\0\ÈâD@gíCÄß\Ã\ZC@\¬\0◊ÇC@Ä\‡CÄ\Î\0íìAÄXí$AÅ\0Éõ?@ç®?@\0\‹x?@8\0\Õ~>@vè>ÄÄ\ÿ>@5\0\¬|=@l\02<Äm\0Y;Äˇ\0q°;@ìû:Äì∑i:@æ\«:@w\È\n7@\ \0œÇ6@ö*)6\0N\¬5\0ç/)4\0Üô3\0\Ã\0∂ë2\0!\0\Ê2\0¢U%2\0N\Ã/\0\Ã\0©ô.\0\Ã\0°ü+\0]\0:z*#\0Õí*\0!z*\0\0','1.0',90,'2026-03-15 06:11:04',NULL,1),(12,'EMP00007','Fingerprint',_binary 'FMR\0 20\0∏\03˛ˇ\0\0Ù&\0\0\0VD@T\0ì bÅ´Ç]Ä\ U[Ä¨\0ítYÄv\0\ÂY@ã£%XÄªWÄA\0\Ì\"VÄA\0âzUÄÜ\0\Ê TÄGf}T@\‘\0TkS@\Ã\0\¬S@\ŸµzRÄ|\0mR@\Â\0tkR@é\ÁR@+\0´O@Û\0\ÌN@q¡%N@ª\0°NÄ\ËäÅNÄ∂\‡qL@\ÂLA>qíKÅi\0ˇDGÄ\Ì\0wlGA\ZôGÅZKùG@\ŸØ|GA\0<\0E@ıXçE@§à#EÅ-\0VTDÅ\0L≤CAA\0°OCÄ^ﬂÄCÅn\0\Ë†CÅ\0w∞AÅv\0\Â†AÅç\0\ÈBAAX\0ÑJ@@w\ÿ @@Y\ÂÅ@@h\›~@@¸\0|?@Ûxá?ÄÚ,§>ÅHbô>Ä\„{x>@v\«#>Å\0ÉX>ÄΩ\0\‹>@≥\0#n=@ı\0+^=AH\0∞ß=AU\0¸¢=Ä\«\0<A@\0óQ;Å@\0`Z;Å{\0÷ü;ÅX;Ä\Âa};ÅA:Ax*ù:ÅMXô:AR\0∏§9Å\0âc9\0\0','1.0',90,'2026-03-15 06:25:24',NULL,1),(13,'EMP00008','Fingerprint',_binary 'FMR\0 20\0∏\03˛ˇ\0\0Ù&\0\0\0VDÄ¸\0´dAAVbAV`@\≈†W@´\0∞iT@\ TÄ§\0\≈RÅ;xFRÄÑAgRA@íÉRÄ\„ŒàR@\Ÿ\0\ﬁbO@v6O@\‘4\0KÄ\¬JÄGsEAµ<DÅÄ\0\‡0C@b\0˜@Å@\0\ËH@ÄY/?@g\0\≈?Äb\0\Ÿ ?Å6™(?AOM)>AObÇ>@G,<@Fa<ÄF\Z;Å\Ã8:Ä\Ë’à9Å-¡9AU*18Ä?\0æ7Ån\0\“37ÄGz7ÅEä(7@K7ÅH<:7A@ôÉ7Au/(6Äm\0\œ6@?-6A åA5i/5\0X\«i5\0K\0\Õ4Ä,4Ü4\0\Õ∫v4\0˜à4\0KF4u\0¯1369K3/áF3*ô)3\ZõC3U\0˝43>J3H%83\0T\0≥2èà2-xG2\0t\0≥2\'Çò2\00 1\0Qøf1J=1\0\0','1.0',90,'2026-03-15 09:30:18',NULL,1),(14,'EMP00004','Fingerprint',_binary 'FMR\0 20\0∏\03˛ˇ\0\0Ù&\0\0\0VD@Æèå\\Ä\Â\0cgYÄú\0yY@q\0ΩXA\"áÅTÅ_®ãTÄÚ\0∂iSÅ\0\œ^RÄ\‹\∆kMA1sáLÅfdçL@\‹ZKAÑKÅZ\0wIJ@\„\ﬂrJÅP\0ßHI@tîÖIA™zI@\€\0\ËH@\ËôxH@v%G@é%#F@¸ëzFA\03ZFÅ@\0à†EÅ \0©§EA/\0ˇîEA\0œßBÅ*çA@\‘\ÌmAÄ~ëÉ@ÅH\0÷ñ?Aá\0ıõ?Ä\÷f$?@\„∏n?Ä\Ã°3>AÖ\0Õû=ÅX†á<@]\'z9ÅR\0\œF8A\03≠7A/2å7ÄY9#7@ÚS|7Ä\€{(6AR\‡+5\0\Ë£\"5\0∂\¬25\0\Ì\Èu4\0ˆr4\0\√∞63	îz1\0\—¸1\0\Âb$1\0\÷á10\0Ou/\0Yq{.\0\Ÿ˘\Z.†-#è-\0˙>å+\0Yõ~+ö*\0Q#|*\0ÚKz*\0t}\'*\0XP{)Öò)\0\0','1.0',90,'2026-03-15 10:22:48',NULL,1);
/*!40000 ALTER TABLE `biometric_templates` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `employee_infos`
--

DROP TABLE IF EXISTS `employee_infos`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `employee_infos` (
  `employee_id` varchar(10) NOT NULL,
  `first_name` varchar(50) NOT NULL,
  `last_name` varchar(50) NOT NULL,
  `position` varchar(50) NOT NULL,
  `date_hired` date NOT NULL,
  `gender` enum('Male','Female') DEFAULT NULL,
  `email` varchar(50) DEFAULT NULL,
  `phone_number` varchar(15) NOT NULL,
  `date_of_birth` date NOT NULL,
  `sss_num` varchar(45) NOT NULL,
  `tin_num` varchar(45) NOT NULL,
  `philhealth_num` varchar(45) NOT NULL,
  `hdmf_num` varchar(45) NOT NULL,
  `monthly_rate` decimal(10,2) NOT NULL,
  `is_minimum_wage_earner` tinyint(1) NOT NULL DEFAULT '0',
  `is_active` tinyint(1) DEFAULT '1',
  `employee_bio` longblob,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`employee_id`),
  UNIQUE KEY `phone_number` (`phone_number`),
  UNIQUE KEY `sss_num` (`sss_num`),
  UNIQUE KEY `tin_num` (`tin_num`),
  UNIQUE KEY `philhealth_num` (`philhealth_num`),
  UNIQUE KEY `hdmf_num` (`hdmf_num`),
  UNIQUE KEY `email` (`email`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `employee_infos`
--

LOCK TABLES `employee_infos` WRITE;
/*!40000 ALTER TABLE `employee_infos` DISABLE KEYS */;
INSERT INTO `employee_infos` VALUES ('DEMO-001','Maria','Santos','Cashier','2026-01-05','Female','maria.santos@demo.com','09171234567','1998-04-15','34-5678901-2','123-456-789-000','12-345678901-2','1234-5678-9',20000.00,0,1,NULL,'2026-03-15 10:27:00','2026-03-15 10:27:00'),('DEMO-002','Juan','Dela Cruz','Stock Clerk','2026-01-05','Male','juan.delacruz@demo.com','09281234567','1995-11-20','34-9876543-1','987-654-321-000','12-987654321-0','9876-5432-1',15000.00,0,1,NULL,'2026-03-15 10:27:00','2026-03-15 10:27:00'),('EMP00001','System','Administrator','Admin','2025-12-14','Male','system@gmail.com','09457726572','2000-12-14','00-001','00-002','00-003','00-004',15000.00,0,1,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQKUBF3pkQDMAxYdjgFkAjhldQFUAQXFbQOsAV55bgJUBV2pbgNgAxI1aQD0Afn1ZQJgAPABZgG8AYwhZgKcAz4NZgC8AZxpYQRwBDI1YgFAA3ZtYQL4A/oNYQHoBIGJYgEUAqYdXQOkASEtWgNkAoJRWQDgAoyRWgP4Aq5VVgEoA8JRVQQoA8I1VgJgA9nxUgQoBTyhTQJsBRh9SgFoANQ1SgJgAV65RgGAAmIVQQLoAiphPQB8Ajn9PgK8AwYtPQIEBBGdPgC8BGZtPQJAAfKROgL0Ar5FOgJgAyoFOQF8A0aVOgF8AoIlNQHEAtyhMgF8AxzFMQHsA+F5MgI0ApIlMQFkA/qpLQE4BBp5KgI0BIyBKgIYAca5IgI4Az3hIQRgBKIlIgOMBKYNIQOMAhJhHQQIA/4tHQJsAnZFGgMgA3YlGgOsBMy1GQNgA6DVFQSUAt5dEgGEBHUZDQRcBVCdDgHoAm3lBQPYA2JNAgHQA8UtAQOEBOik9gPwA2zU9QJgApYs8QIIAoYk7gG8AvDE4QIABZxY3AAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-14 00:12:03','2025-12-14 00:13:39'),('EMP00002','Johncarl','Librea','CEO','2004-03-27','Male','johncarl@gmail.com','09352910610','0001-01-01','000-1','000-2','000-3','000-4',15000.00,0,1,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQHAA1oxkQFsA8odkgPMBLYFgQQUBUSdegKsBI3BdQMkBKXVcQGQApYJbQFkAOh1aQFYAz4VZQEYAx4FYQM4ARlxYQL8AeqZYQKMAdgpWgMIA5n9WQPMBaSBVgIYBbLJUgOgAh5pUQNcALlpTQOsAvI1TQHsBSVxTQIABaQVTgNkBcRtSQIABA5ZSQJgA0CJQgI4A1SdPgLYAOwJPQGoA/I1OQKUBaQdOQK4AzHxNQNAA/39MQQIA6ItLgFABPyBJgNsAbqJIgKUAnRhIgJEA6ydIgHwBGQBIQLgBZRdGgNUAp5dFgGABSrBEQK0Ak3hCgLYAvok/QJEBKkw/QDIA2yQ/QMIBcWs/QGwBVl49gLgAtI89gKsAjQY7gLQBYxc7QKMA8HE7gC4AxCM6gJ4BbQY6QIsA7DI5gIQBEjc4gC4AsYM4QRUA1Y84QHQBKTY4gNgArzw3AF8BQK81AOEBe200AC0AviU0AIYBIwszAJUBa2AxAJABJBMwAI4BHk0wAC8A1n8vAK0Ar6kvARcAv5QtAIgBGkEsAAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-14 00:16:48','2025-12-14 00:17:00'),('EMP00003','Keilah','Capina','Secretary','2025-12-05','Female','keilah@gmail.com','09457726575','2000-12-04','000-001','000-002','000-0003','000-0004',12500.00,0,1,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQGkA8iJeQQQA8IZdgJcBQmRcgK0AeRlbQQIA/y9bgNAAbAVZQJcBE3FZQKsAH3NZgLQA9ndXQG4BKxJXgK4ArxtWgHsARnxVgIYAWR9UQFYAsXxUQGoAFR5TgNgA9n1TgHYBDxlTQH4BJRJTQLEAKQ9SgKUAVhdRgHwA3SNRgL8A1XlPgRUAeZJPQJwBHxxPgMQAiK9OQQ8A5otMgE0BBB9MgD0BDB5MQFkAVh9MQGwBVAZMgG8BZgRMgFkBChpLQKIBXBBLQJAAxSJLgQQAu4lKQO4AeZRJQPYAI6hIQPAAIa1GQC8A63hEQM8AtIlCQC4A3HpCgNIAiW5BgPwAvIlAQLgA/yE/QDMBOGI+QMkAu4c8gGEBEBk8QGMBFRc8gDkBHgY7gDwBRgU7gDoBS2M5gPwAwjI5QR8AwpE5QHABcFs5QOMAEwY4gL8AunM4gDQBJQg4QSIAjYs3ARoAaJ41AQsBCYE0ALYBcGU0ANgAmo0zACcAsB8zAC8A8HgzADUBDWwyASMApZIyAJgBawUyAPwA4YMxAAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-16 10:44:32','2025-12-16 10:46:01'),('EMP00004','Crystal Rhyze','Ricaborda','Payroll Analyst','2025-12-05','Female','crystal@gmail.com','09823725643','0001-01-01','001-001','002-002','003-003','004-004',1500.00,0,1,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQFAA8yNfQLIAqYJeQDgAbXdcQDMBBB5aQI0BD3RaQEoBChdZgKcAyoFXgCwBMAZXgEgBOghXgJcA13xWQJMBUhRWQHsBTA9TQDwBHwlSgHUA/h9RgGwBMxRRgI4BF3FRQFkBDxdPQJYAmn1OgGAA5SNOQNgAuolNQIEBORdMQGMASnlLQI4BGnFKgEYBUgJKQMIAdo9GQKUAgI9GQLoAbEpFgGkAPBlDQQUAqylDgHQAyH1CQN4AwilCQPMAvC1BQL0AZpRBQCwAaBw/gJ0AnoI+gP4AupE9QG4AyCQ8QGYAL3U7QREAoT85gQwAqZg5gOMAp404gOkAsDY4QOMAtC03gCEAfSQ2QN0A3SI2QQIAvpQ2gPYAqYw1AOsAxIg0APkAujkzAJ0AincyARwAq50yAOUAy4gyAPEAmzQwAR0AoUEwARAAt5YwAM8AW5wwAJwAk4EvAN0A1yUvAPUAsZQuAHoAJRctAGkBaQIsARYAu5gsAC0AWR4rAJwAgnUrAQ8Am5QqAEIBaVcqAKMAdG4qABwA7HUqAAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-16 12:31:14','2025-12-17 01:59:06'),('EMP00005','Ravenala','Regidor','Graphic Designer','2025-12-01','Female','ravenala@gmail.com','09399936589','0001-01-01','009-01','009-02','009-03','009-04',19000.00,0,0,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQIcAr4JigOsAZlRhQHUAroFfgNABL3FdQKcA849dQMwAU2xcgL4AeQpbgM8A/HNagQwAO0pagPwA8YVZgKIBWGJZQNIA1XpYgHEAYiBWQP8A14lWgL8A1yhUgOoA7IJUQDgAvo9TgNgBNnNTgFQAwjVSQMkAzB1RQLwA8TFQgP4AKaVOgM8BEnNOgL8AFWROgMoA6CJNgOsAR6ZNQQwAg0dNgMkA8yJMgRAAG05KgP4Ag5tKQN0A8XxKQJYAHg9JQQsAFUtIgN0AX6RHgQgAsYxHgNUAxINHgOQAqoxGgQIAL6BFQL4BPmZFQQoAfUdFgR0A84tEgFsAsCVDQPsAp41CQREAlJFBgRwBMCtBQQQAkEJAQDoAxZA/gJEAPBY/gE4AuzE+QGAA8n8+gNkBSRw+gJYBWgg+gFYA0CI+gGkBAyk+gN0BQHg9gIcAJhc8QP8AlkQ7gNgAsYg7gQ8AikQ5QMoApHw5gE0AtjE5gQsAaZ45gFAA1zI5QFYAsCU3gFMAq4k2QNQAsIQ1gSkAvDY1AQsAlZY0AAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-17 04:11:40','2026-03-12 09:23:44'),('EMP00006','Adrian','Diaz','Janitor','2025-12-05','Male','adrian@gmail.com','0935958643','0001-01-01','87566','5755875','56765','56776575',200.00,0,0,_binary '<?xml version=\"1.0\" encoding=\"UTF-8\"?><Fid><Bytes>Rk1SACAyMAABuAAz/v8AAAFlAYgAxQDFAQAAAFZEQHcAdlBdgDgA0RlcQHAAoFhcQF0BE4xbQIABUZlbQEUBJIdagE4AQFZZgI0A1VFZgLoBRThZQQUBEptZQIAAVU1YgHYBGpZWQOkBOY1WQMoBRIlVgJgBEERUgGQA6WxUQN0BF5RUQDgBSYxUQCIA7htTgJYBMZ1TQK0BPkFTQFMAna9SQFsBPJBSQPUBV4lSQI4A7E9RgL4BaS1RQC8AhG5QQCIBA4FQQJYAbqJPgLoBVzpPgK8Ab0tOQPYBEphOQEkAemBNQPwA4qJNQQAA955MQFkBX5JMQFAAbK9LQDgAL69KQG8AK01JQHYA/KJIgKEBP0JHgEMAjmVGQFMBa5FGgQQAu6xFgHEBSZRFgDUBYI9EgIQAu6BDgEAAk2lCQRAAxKlBQSUAfDpBgFABCoVAgRAA0qc9QDUBXI45gHwAulI5gCIAj243QQYAtEg3QGYBCYw3QEAAmG42gQoAoKM2gRUAvE02gQwAcUE1QHEBEpE1QCIBVi81ABgAvnQ1ABwBBnw0AQQAfaE0APwAY5syAKUBSUEyAAA=</Bytes><Format>1769473</Format><Version>1.0.0</Version></Fid>','2025-12-17 05:34:10','2025-12-17 05:39:30'),('EMP00007','Tester','Account','Tester','2026-03-10','Male','tester@gmail.com','09457726578','2004-03-26','342341','89856','345645','534536',15000.00,0,1,NULL,'2026-03-12 08:52:55','2026-03-12 12:58:04'),('EMP00008','Angelyn','Tesio','Manager','2026-03-15','Female','ange@gmail.com','09653368769','2002-11-19','435645','23465','432534','6345345',50000.00,0,1,NULL,'2026-03-15 09:29:21','2026-03-15 10:50:36');
/*!40000 ALTER TABLE `employee_infos` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `holidays`
--

DROP TABLE IF EXISTS `holidays`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `holidays` (
  `holiday_id` int NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) DEFAULT NULL,
  `holiday_name` varchar(255) NOT NULL,
  `holiday_date` date NOT NULL,
  `holiday_type` enum('Regular','Special','Legal') DEFAULT 'Regular',
  `is_recurring` tinyint(1) DEFAULT '1',
  `description` text,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`holiday_id`),
  UNIQUE KEY `unique_holiday` (`holiday_date`),
  KEY `employee_id` (`employee_id`),
  KEY `idx_holiday` (`holiday_date`),
  CONSTRAINT `holidays_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`)
) ENGINE=InnoDB AUTO_INCREMENT=10 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `holidays`
--

LOCK TABLES `holidays` WRITE;
/*!40000 ALTER TABLE `holidays` DISABLE KEYS */;
INSERT INTO `holidays` VALUES (5,'EMP00001','Christmas Day','2025-12-25','Regular',1,'Regular holiday','2025-12-16 10:10:57'),(6,'EMP00001','Rizal Day','2025-12-30','Regular',1,'Regular holiday','2025-12-16 10:10:57'),(8,NULL,'New Year\'s Day','2026-01-01','Regular',1,NULL,'2026-03-15 10:27:00'),(9,NULL,'EDSA People Power Revolution','2026-02-25','Special',1,NULL,'2026-03-15 10:27:00');
/*!40000 ALTER TABLE `holidays` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `leave_applications`
--

DROP TABLE IF EXISTS `leave_applications`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `leave_applications` (
  `leave_id` int NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) NOT NULL,
  `leave_name` varchar(50) NOT NULL,
  `start_date` date NOT NULL,
  `end_date` date NOT NULL,
  `total_days` decimal(5,2) NOT NULL,
  `reason` text,
  `is_paid` tinyint(1) DEFAULT '1',
  `status` enum('Pending','Approved','Rejected','Cancelled') DEFAULT 'Pending',
  `approved_by` varchar(10) DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`leave_id`),
  KEY `approved_by` (`approved_by`),
  KEY `idx_employee_leave` (`employee_id`,`start_date`),
  KEY `idx_status_leave` (`status`,`start_date`),
  CONSTRAINT `leave_applications_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`),
  CONSTRAINT `leave_applications_ibfk_2` FOREIGN KEY (`approved_by`) REFERENCES `employee_infos` (`employee_id`)
) ENGINE=InnoDB AUTO_INCREMENT=5 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `leave_applications`
--

LOCK TABLES `leave_applications` WRITE;
/*!40000 ALTER TABLE `leave_applications` DISABLE KEYS */;
INSERT INTO `leave_applications` VALUES (2,'EMP00002','Personal Leave','2025-12-16','2025-12-16',1.00,'broken ko',1,'Rejected','EMP00001','2025-12-16 14:36:39','2025-12-17 00:37:42'),(3,'EMP00003','Emergency Leave','2025-12-17','2025-12-19',3.00,'Wala nakoy allowance',1,'Approved','EMP00001','2025-12-17 00:50:37','2025-12-17 00:51:16'),(4,'EMP00002','Other','2025-12-17','2025-12-23',7.00,'gikapoy nako',1,'Rejected','EMP00001','2025-12-17 01:13:16','2025-12-17 05:44:16');
/*!40000 ALTER TABLE `leave_applications` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `payroll_calculations`
--

DROP TABLE IF EXISTS `payroll_calculations`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `payroll_calculations` (
  `payroll_id` bigint NOT NULL AUTO_INCREMENT,
  `user_id` int NOT NULL,
  `employee_id` varchar(10) DEFAULT NULL,
  `period_id` int NOT NULL,
  `basic_salary` decimal(10,2) DEFAULT '0.00',
  `monthly_rate` decimal(10,2) DEFAULT '0.00',
  `daily_rate` decimal(10,2) DEFAULT '0.00',
  `overtime_hours` decimal(8,2) DEFAULT '0.00',
  `overtime_pay` decimal(10,2) DEFAULT '0.00',
  `regular_holiday_pay` decimal(10,2) DEFAULT '0.00',
  `special_holiday_pay` decimal(10,2) DEFAULT '0.00',
  `night_differential` decimal(10,2) DEFAULT '0.00',
  `allowance` decimal(10,2) DEFAULT '0.00',
  `bonus` decimal(10,2) DEFAULT '0.00',
  `gross_pay` decimal(10,2) DEFAULT '0.00',
  `tax_deduction` decimal(10,2) DEFAULT '0.00',
  `cash_advance` decimal(10,2) DEFAULT '0.00',
  `late_deductions` decimal(10,2) DEFAULT '0.00',
  `absence_deductions` decimal(10,2) DEFAULT '0.00',
  `undertime_deductions` decimal(10,2) DEFAULT '0.00',
  `loan_deductions` decimal(10,2) DEFAULT '0.00',
  `other_deductions` decimal(10,2) DEFAULT '0.00',
  `total_deductions` decimal(10,2) DEFAULT '0.00',
  `employee_contribution` decimal(10,2) DEFAULT '0.00',
  `sss_deduction` decimal(10,2) DEFAULT '0.00',
  `phic_deduction` decimal(10,2) DEFAULT '0.00',
  `hdmf_deduction` decimal(10,2) DEFAULT '0.00',
  `net_pay` decimal(10,2) DEFAULT '0.00',
  `days_present` int DEFAULT '0',
  `days_absent` int DEFAULT '0',
  `hours_worked` decimal(8,2) DEFAULT '0.00',
  `payment_status` enum('Pending','Paid','Failed') DEFAULT 'Pending',
  `paid_date` date DEFAULT NULL,
  `processed_date` datetime DEFAULT NULL,
  `processed_by` varchar(100) DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`payroll_id`),
  UNIQUE KEY `uq_employee_period` (`employee_id`,`period_id`),
  KEY `idx_period_payroll` (`period_id`,`payment_status`),
  KEY `idx_employee_payroll` (`employee_id`),
  KEY `idx_user_id` (`user_id`),
  CONSTRAINT `payroll_calculations_ibfk_1` FOREIGN KEY (`user_id`) REFERENCES `system_users` (`user_id`),
  CONSTRAINT `payroll_calculations_ibfk_2` FOREIGN KEY (`period_id`) REFERENCES `payroll_periods` (`period_id`)
) ENGINE=InnoDB AUTO_INCREMENT=69 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `payroll_calculations`
--

LOCK TABLES `payroll_calculations` WRITE;
/*!40000 ALTER TABLE `payroll_calculations` DISABLE KEYS */;
INSERT INTO `payroll_calculations` VALUES (2,1,'EMP00002',3,7500.00,15000.00,576.92,3.00,270.43,0.00,0.00,0.00,0.00,0.00,7770.43,0.00,0.00,0.00,0.00,721.15,0.00,0.00,1296.15,575.00,337.50,187.50,50.00,6474.28,13,0,94.00,'Paid','2025-12-20','2026-03-15 20:36:23','Admin','2025-12-16 10:10:57','2026-03-15 12:36:23'),(12,1,'DEMO-002',903,3461.54,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,3461.54,0.00,0.00,12.02,0.00,0.00,0.00,0.00,542.79,530.77,311.54,173.08,46.15,2918.75,6,6,47.92,'Pending',NULL,'2026-05-23 15:24:21','System Administrator','2026-03-15 10:27:20','2026-05-23 07:24:21'),(16,1,'DEMO-001',903,8461.54,20000.00,769.23,0.00,0.00,0.00,0.00,0.00,0.00,0.00,8461.54,0.00,0.00,1.60,0.00,0.00,0.00,0.00,693.90,692.30,415.38,230.77,46.15,7767.64,11,1,88.00,'Pending',NULL,'2026-05-23 15:04:11','System Administrator','2026-03-15 10:39:09','2026-05-23 07:04:11'),(18,1,'EMP00001',903,1153.85,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1153.85,0.00,0.00,1860.58,0.00,0.00,0.00,0.00,2391.35,530.77,311.54,173.08,46.15,-1237.50,2,10,0.00,'Pending',NULL,'2026-05-23 12:09:39','System Administrator','2026-03-15 10:39:19','2026-05-23 04:09:39'),(23,1,'EMP00007',903,0.00,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,530.77,530.77,311.54,173.08,46.15,-530.77,0,12,0.00,'Pending',NULL,'2026-05-23 15:23:36','System Administrator','2026-03-15 10:41:01','2026-05-23 07:23:36'),(25,1,'EMP00008',903,0.00,50000.00,1923.08,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1246.15,1246.15,623.08,576.92,46.15,-1246.15,0,12,0.00,'Pending',NULL,'2026-03-15 18:41:11','System Administrator','2026-03-15 10:41:11','2026-03-15 10:41:11'),(26,1,'EMP00003',903,961.54,12500.00,480.77,1.50,112.68,0.00,0.00,0.00,0.00,0.00,1074.22,0.00,0.00,22.04,0.00,0.00,0.00,0.00,472.04,450.00,259.62,144.23,46.15,602.18,2,10,16.00,'Pending',NULL,'2026-03-15 20:35:31','System Administrator','2026-03-15 10:41:44','2026-03-15 12:35:31'),(31,1,'EMP00004',903,0.00,1500.00,57.69,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,205.38,205.38,83.08,115.38,6.92,-205.38,0,12,0.00,'Pending',NULL,'2026-03-15 20:31:06','System Administrator','2026-03-15 10:43:44','2026-03-15 12:31:06'),(32,1,'EMP00001',902,0.00,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1017.31,1017.31,597.12,331.73,88.46,-1017.31,0,23,0.00,'Pending',NULL,'2026-03-15 18:44:02','System Administrator','2026-03-15 10:44:02','2026-03-15 10:44:02'),(33,1,'DEMO-001',902,15384.62,20000.00,769.23,0.00,0.00,0.00,0.00,0.00,0.00,0.00,15384.62,0.00,0.00,19.23,0.00,0.00,0.00,0.00,1346.15,1326.92,796.15,442.31,88.46,14038.46,20,3,159.72,'Pending',NULL,'2026-03-15 18:44:15','System Administrator','2026-03-15 10:44:15','2026-03-15 10:44:15'),(35,1,'DEMO-001',3,0.00,20000.00,769.23,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,750.00,750.00,450.00,250.00,50.00,-750.00,0,13,0.00,'Pending',NULL,'2026-03-15 18:46:28','System Administrator','2026-03-15 10:46:28','2026-03-15 10:46:28'),(36,1,'DEMO-001',4,0.00,20000.00,769.23,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,634.62,634.62,380.77,211.54,42.31,-634.62,0,11,0.00,'Pending',NULL,'2026-03-15 18:46:32','System Administrator','2026-03-15 10:46:32','2026-03-15 10:46:32'),(40,1,'EMP00004',3,0.00,1500.00,57.69,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,222.50,222.50,90.00,125.00,7.50,-222.50,0,13,0.00,'Pending',NULL,'2026-03-15 20:31:12','System Administrator','2026-03-15 12:31:12','2026-03-15 12:31:12'),(41,1,'EMP00004',4,57.69,1500.00,57.69,0.00,0.00,0.00,0.00,0.00,0.00,0.00,57.69,0.00,0.00,6.97,0.00,50.72,0.00,0.00,245.96,188.27,76.15,105.77,6.35,-188.27,1,10,0.80,'Pending',NULL,'2026-03-15 20:31:17','System Administrator','2026-03-15 12:31:17','2026-03-15 12:31:17'),(42,1,'EMP00004',10,57.69,1500.00,57.69,0.00,0.00,0.00,0.00,0.00,0.00,0.00,57.69,0.00,0.00,6.97,0.00,50.72,0.00,0.00,177.50,119.81,48.46,67.31,4.04,-119.81,1,6,0.80,'Pending',NULL,'2026-03-15 20:31:21','System Administrator','2026-03-15 12:31:21','2026-03-15 12:31:21'),(43,1,'EMP00003',10,0.00,12500.00,480.77,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1442.31,0.00,0.00,0.00,0.00,0.00,0.00,0.00,150.00,150.00,86.54,48.08,15.38,1292.31,0,4,0.00,'Pending',NULL,'2026-03-15 20:31:57','System Administrator','2026-03-15 12:31:25','2026-03-15 12:31:57'),(44,1,'EMP00003',3,0.00,12500.00,480.77,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,487.50,487.50,281.25,156.25,50.00,-487.50,0,13,0.00,'Pending',NULL,'2026-03-15 20:31:29','System Administrator','2026-03-15 12:31:29','2026-03-15 12:31:29'),(45,1,'EMP00003',4,480.77,12500.00,480.77,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1923.08,0.00,0.00,637.02,0.00,0.00,0.00,0.00,937.02,300.00,173.08,96.15,30.77,986.06,1,7,2.80,'Pending',NULL,'2026-03-15 20:31:51','System Administrator','2026-03-15 12:31:32','2026-03-15 12:31:51'),(49,1,'EMP00003',901,0.00,12500.00,480.77,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,975.00,975.00,562.50,312.50,100.00,-975.00,0,26,0.00,'Pending',NULL,'2026-03-15 20:32:00','System Administrator','2026-03-15 12:32:00','2026-03-15 12:32:00'),(50,1,'EMP00003',902,0.00,12500.00,480.77,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,862.50,862.50,497.60,276.44,88.46,-862.50,0,23,0.00,'Pending',NULL,'2026-03-15 20:32:03','System Administrator','2026-03-15 12:32:03','2026-03-15 12:32:03'),(55,1,'EMP00002',903,1153.85,15000.00,576.92,4.78,430.89,0.00,0.00,0.00,0.00,0.00,1584.74,0.00,0.00,340.14,0.00,0.00,0.00,0.00,870.91,530.77,311.54,173.08,46.15,713.82,2,10,15.30,'Pending',NULL,'2026-03-15 20:35:49','System Administrator','2026-03-15 12:35:49','2026-03-15 12:35:49'),(56,1,'EMP00002',901,0.00,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1150.00,1150.00,675.00,375.00,100.00,-1150.00,0,26,0.00,'Pending',NULL,'2026-03-15 20:36:00','System Administrator','2026-03-15 12:36:00','2026-03-15 12:36:00'),(57,1,'EMP00002',10,576.92,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,576.92,0.00,0.00,40.87,0.00,229.57,0.00,0.00,580.04,309.61,181.73,100.96,26.92,-3.12,1,6,5.05,'Pending',NULL,'2026-03-15 20:36:07','System Administrator','2026-03-15 12:36:07','2026-03-15 12:36:07'),(58,1,'EMP00002',4,1153.85,15000.00,576.92,0.00,0.00,0.00,0.00,0.00,0.00,0.00,1153.85,0.00,0.00,805.29,0.00,229.57,0.00,0.00,1521.40,486.54,285.58,158.65,42.31,-367.55,2,9,5.05,'Pending',NULL,'2026-03-15 20:36:20','System Administrator','2026-03-15 12:36:20','2026-03-15 12:36:20');
/*!40000 ALTER TABLE `payroll_calculations` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `payroll_rules`
--

DROP TABLE IF EXISTS `payroll_tax_brackets`;
DROP TABLE IF EXISTS `payroll_rules`;
CREATE TABLE IF NOT EXISTS payroll_rules (
  rule_id                             int NOT NULL AUTO_INCREMENT,
  effective_date                      date NOT NULL,
  ot_regular_multiplier               decimal(6,4) NOT NULL DEFAULT 1.2500,
  ot_rest_day_multiplier              decimal(6,4) NOT NULL DEFAULT 1.3000,
  ot_regular_holiday_multiplier       decimal(6,4) NOT NULL DEFAULT 2.6000,
  ot_special_holiday_multiplier       decimal(6,4) NOT NULL DEFAULT 1.6900,
  rest_day_worked_multiplier          decimal(6,4) NOT NULL DEFAULT 1.3000,
  regular_holiday_worked_multiplier   decimal(6,4) NOT NULL DEFAULT 2.0000,
  regular_holiday_unworked_multiplier decimal(6,4) NOT NULL DEFAULT 1.0000,
  special_holiday_worked_multiplier   decimal(6,4) NOT NULL DEFAULT 1.3000,
  regular_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 2.6000,
  special_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 1.5000,
  ot_regular_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 3.3800,
  ot_special_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 1.9500,
  night_diff_rate                     decimal(6,4) NOT NULL DEFAULT 0.1000,
  sss_employee_rate                   decimal(6,4) NOT NULL DEFAULT 0.0500,
  sss_msc_floor                       decimal(12,2) NOT NULL DEFAULT 5000.00,
  sss_msc_ceiling                     decimal(12,2) NOT NULL DEFAULT 35000.00,
  sss_msc_step                        decimal(12,2) NOT NULL DEFAULT 500.00,
  philhealth_employee_rate            decimal(6,4) NOT NULL DEFAULT 0.0250,
  philhealth_min_share                decimal(12,2) NOT NULL DEFAULT 250.00,
  philhealth_max_share                decimal(12,2) NOT NULL DEFAULT 2500.00,
  hdmf_low_rate                       decimal(6,4) NOT NULL DEFAULT 0.0100,
  hdmf_low_threshold                  decimal(12,2) NOT NULL DEFAULT 1500.00,
  hdmf_rate                           decimal(6,4) NOT NULL DEFAULT 0.0200,
  hdmf_max_fund_salary                decimal(12,2) NOT NULL DEFAULT 10000.00,
  notes                               varchar(255) DEFAULT NULL,
  created_by                          varchar(100) DEFAULT NULL,
  created_at                          timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at                          timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (rule_id),
  UNIQUE KEY uq_rules_effective (effective_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Table structure for table `payroll_tax_brackets`
--

CREATE TABLE IF NOT EXISTS payroll_tax_brackets (
  bracket_id    int NOT NULL AUTO_INCREMENT,
  rule_id       int NOT NULL,
  annual_over   decimal(14,2) NOT NULL,
  base_tax      decimal(14,2) NOT NULL DEFAULT 0.00,
  rate          decimal(6,4) NOT NULL DEFAULT 0.0000,
  PRIMARY KEY (bracket_id),
  UNIQUE KEY uq_rule_bracket (rule_id, annual_over),
  CONSTRAINT payroll_tax_brackets_ibfk_1 FOREIGN KEY (rule_id)
    REFERENCES payroll_rules (rule_id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

--
-- Table structure for table `payroll_periods`
--

DROP TABLE IF EXISTS `payroll_periods`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `payroll_periods` (
  `period_id` int NOT NULL AUTO_INCREMENT,
  `user_id` int DEFAULT NULL,
  `period_name` varchar(100) NOT NULL,
  `start_date` date NOT NULL,
  `end_date` date NOT NULL,
  `pay_date` date NOT NULL,
  `status` enum('Draft','Processing','Completed','Locked') DEFAULT 'Draft',
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`period_id`),
  UNIQUE KEY `unique_period` (`user_id`,`start_date`,`end_date`),
  KEY `idx_period` (`user_id`,`start_date`),
  CONSTRAINT `payroll_periods_ibfk_1` FOREIGN KEY (`user_id`) REFERENCES `system_users` (`user_id`)
) ENGINE=InnoDB AUTO_INCREMENT=904 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `payroll_periods`
--

LOCK TABLES `payroll_periods` WRITE;
/*!40000 ALTER TABLE `payroll_periods` DISABLE KEYS */;
INSERT INTO `payroll_periods` VALUES (3,1,'December 1-15, 2025','2025-12-01','2025-12-15','2025-12-20','Locked','2025-12-16 10:10:57','2025-12-16 13:54:20'),(4,1,'December 2025 - 2nd Quincena','2025-12-16','2025-12-30','2025-12-31','Draft','2025-12-16 10:32:17','2025-12-17 04:08:20'),(10,1,'1st Week','2025-12-17','2025-12-24','2025-12-30','Completed','2025-12-17 05:47:40','2026-03-11 03:20:39'),(901,NULL,'January 2026','2026-01-01','2026-01-31','0000-00-00','Draft','2026-03-15 10:27:00','2026-03-15 10:37:46'),(902,NULL,'February 2026','2026-02-01','2026-02-28','0000-00-00','Draft','2026-03-15 10:27:00','2026-03-15 10:37:46'),(903,NULL,'March 2026 (1-15)','2026-03-01','2026-03-15','0000-00-00','Draft','2026-03-15 10:27:00','2026-03-15 10:37:46');
/*!40000 ALTER TABLE `payroll_periods` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `system_users`
--

DROP TABLE IF EXISTS `system_users`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `system_users` (
  `user_id` int NOT NULL AUTO_INCREMENT,
  `employee_id` varchar(10) DEFAULT NULL,
  `username` varchar(50) NOT NULL,
  `password` varchar(100) NOT NULL,
  `user_role` enum('Admin','HR','Manager','Payroll','Employee') NOT NULL,
  `is_active` tinyint(1) DEFAULT '1',
  `last_login` timestamp NULL DEFAULT NULL,
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`user_id`),
  UNIQUE KEY `username` (`username`),
  UNIQUE KEY `employee_id` (`employee_id`),
  KEY `idx_user_role` (`user_role`),
  KEY `idx_username` (`username`),
  CONSTRAINT `system_users_ibfk_1` FOREIGN KEY (`employee_id`) REFERENCES `employee_infos` (`employee_id`) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB AUTO_INCREMENT=11 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `system_users`
--

-- NOTE: the seeded accounts below have UNUSABLE placeholder BCrypt hashes (no plain-text
-- passwords are stored in this file). Before first use, set a real password by generating a
-- BCrypt hash (cost 12) and running, for example:
--   UPDATE `system_users` SET `password` = '<bcrypt hash>' WHERE `username` = 'admin';
--
LOCK TABLES `system_users` WRITE;
/*!40000 ALTER TABLE `system_users` DISABLE KEYS */;
INSERT INTO `system_users` VALUES (1,'EMP00001','admin','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Admin',1,'2026-05-23 07:22:53','2025-12-14 00:12:03','2026-05-23 07:22:53'),(2,'EMP00002','johncarl','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,'2026-03-12 08:02:35','2025-12-14 01:07:20','2026-03-12 08:02:35'),(5,'EMP00003','keilah','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,'2025-12-17 05:45:23','2025-12-16 10:44:32','2025-12-17 05:45:23'),(6,'EMP00005','ravenala','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,'2025-12-17 04:14:28','2025-12-17 04:14:19','2025-12-17 04:14:28'),(7,'EMP00004','taltal','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Payroll',1,'2026-03-12 10:58:05','2026-03-12 08:05:01','2026-03-12 10:58:05'),(8,'EMP00007','test','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,'2026-03-12 14:07:09','2026-03-12 12:13:55','2026-03-12 14:07:09'),(9,'DEMO-001','maria.santos','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,NULL,'2026-03-15 10:27:00','2026-03-15 10:27:00'),(10,'DEMO-002','juan.delacruz','$2b$12$7frIU3hjd0jtXstgLsRJOuUYnUH0NwuTXik4/9ZCU8xufqTAwhBqG','Employee',1,NULL,'2026-03-15 10:27:00','2026-03-15 10:27:00');
/*!40000 ALTER TABLE `system_users` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `work_schedule`
--

DROP TABLE IF EXISTS `work_schedule`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `work_schedule` (
  `schedule_id` int NOT NULL AUTO_INCREMENT,
  `schedule_name` varchar(100) NOT NULL DEFAULT 'Standard',
  `shift_start` time NOT NULL DEFAULT '08:00:00',
  `shift_end` time NOT NULL DEFAULT '17:00:00',
  `break_duration_minutes` int NOT NULL DEFAULT '60',
  `grace_period_minutes` int NOT NULL DEFAULT '10',
  `ot_threshold_minutes` int NOT NULL DEFAULT '30',
  `working_days_per_month` int NOT NULL DEFAULT '26',
  `standard_hours_per_day` int NOT NULL DEFAULT '8',
  `is_default` tinyint(1) NOT NULL DEFAULT '1',
  `created_at` timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`schedule_id`)
) ENGINE=InnoDB AUTO_INCREMENT=2 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `work_schedule`
--

LOCK TABLES `work_schedule` WRITE;
/*!40000 ALTER TABLE `work_schedule` DISABLE KEYS */;
INSERT INTO `work_schedule` VALUES (1,'Standard','08:00:00','17:00:00',60,10,30,26,8,1,'2026-03-15 10:03:34');
/*!40000 ALTER TABLE `work_schedule` ENABLE KEYS */;
UNLOCK TABLES;
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;

-- Dump completed on 2026-05-28 13:32:00
