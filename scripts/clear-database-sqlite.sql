-- ============================================
-- SCRIPT: clear-database-sqlite.sql
-- Version para SQLite (desarrollo local)
-- Vacia todas las tablas de datos transaccionales
-- de manera segura, respetando foreign keys
--
-- CONSERVA (datos de configuracion del sistema):
--   - Modes (modos de operacion del sistema)
--   - Roles (roles del sistema, TenantId IS NULL)
--   - RoleHierarchies (jerarquia de roles del sistema)
--   - GroupTypeDefinitions (definiciones de tipos de grupo del sistema)
--
-- ELIMINA (datos transaccionales):
--   - Todas las asistencias y validaciones
--   - Todas las personas y sus roles
--   - Todos los grupos y ubicaciones
--   - Todos los tenants y configuraciones
--   - Todos los dispositivos y archivos
--   - Todos los horarios y turnos
--   - Todos los logs de auditoria
--
-- USO:
--   sqlite3 puntualito.db < clear-database-sqlite.sql
--
-- ADVERTENCIA:
--   Este script ELIMINA DATOS de forma irreversible.
--   Asegurese de tener un backup antes de ejecutar.
-- ============================================

-- ============================================
-- TODO EN UNA TRANSACCION
--
-- El modo de falla a evitar no es "el script falla": es "falla A LA MITAD" y deja
-- la base con parte de los datos borrados. SQLite no tiene TRY/CATCH, asi que la
-- atomicidad depende de que el cliente ABORTE al primer error:
--
--     sqlite3 app.db ".bail on" ".read clear-database-sqlite.sql"
--
-- Sin .bail on, sqlite3 sigue de largo igual que sqlcmd y el COMMIT del final
-- confirma una limpieza incompleta.
--
-- El PRAGMA va ANTES del BEGIN: en SQLite foreign_keys no se puede cambiar dentro
-- de una transaccion (se ignora en silencio).
-- ============================================

-- ============================================
-- PASO 1: DESHABILITAR FOREIGN KEYS
-- SQLite usa PRAGMA para controlar foreign keys
-- ============================================
PRAGMA foreign_keys = OFF;

BEGIN TRANSACTION;

-- ============================================
-- PASO 2: ELIMINAR DATOS DE TABLAS DEPENDIENTES
-- Orden: De mayor dependencia a menor dependencia
-- ============================================

-- ----------------------------------------
-- 2.0 TABLAS QUE EL SCRIPT NO CONOCIA
--
-- Ocho tablas de features agregadas DESPUES de que se escribio este script. En la
-- version de SQL Server esto reventaba al rehabilitar las foreign keys con WITH
-- CHECK (Msg 547: ActivationCodes apuntando a Personas borradas). En SQLite el
-- PRAGMA no revalida nada, asi que no da error: simplemente deja filas huerfanas
-- sin avisar, que para una base de desarrollo es peor, porque se descubre despues.
--
-- NO se tocan las tablas de Hangfire: son del scheduler, no datos de empresas.
-- ----------------------------------------
DELETE FROM ActivationCodes;
DELETE FROM ApiKeyUsageLogs;
DELETE FROM TenantApiKeys;
DELETE FROM DeviceRawLogs;
DELETE FROM UnmatchedDeviceLogs;
DELETE FROM DirtySummaries;
DELETE FROM HourlyRates;
DELETE FROM EmployeeCategories;

-- ----------------------------------------
-- 2.1 TABLAS DE VALIDACIONES Y ESTADOS
-- ----------------------------------------
DELETE FROM AttendanceValidations;
DELETE FROM AttendanceStates;

-- ----------------------------------------
-- 2.2 TABLAS DE ASISTENCIA
-- ----------------------------------------
DELETE FROM Attendances;

-- ----------------------------------------
-- 2.3 TABLAS DE RESUMENES DIARIOS
-- ----------------------------------------
DELETE FROM DailyAttendanceSummaries;

-- ----------------------------------------
-- 2.4 TABLAS DE ASIGNACIONES DE HORARIOS
-- ----------------------------------------
DELETE FROM ScheduleAssignments;

-- ----------------------------------------
-- 2.5 TABLAS DE PLANTILLAS DE TURNOS
-- ----------------------------------------
DELETE FROM ShiftTemplates;

-- ----------------------------------------
-- 2.6 TABLAS DE SOLICITUDES Y HORARIOS LEGACY
-- ----------------------------------------
DELETE FROM LeaveRequests;
DELETE FROM WorkSchedules;

-- ----------------------------------------
-- 2.7 TABLAS DE CONFIGURACION DE PERSONAS
-- ----------------------------------------
DELETE FROM PersonAuthMethods;
DELETE FROM PersonBiometricSettings;

-- ----------------------------------------
-- 2.8 TABLA DE ROLES DE PERSONAS
-- ----------------------------------------
DELETE FROM PersonaRoles;

-- ----------------------------------------
-- 2.9 TABLA DE DISPOSITIVOS
-- ----------------------------------------
DELETE FROM Devices;

-- ----------------------------------------
-- 2.10 TABLA DE ARCHIVOS
-- ----------------------------------------
DELETE FROM Files;

-- ----------------------------------------
-- 2.11 TABLA DE LOGS DE AUDITORIA
-- ----------------------------------------
DELETE FROM AuditLogs;

-- ----------------------------------------
-- 2.12 TABLA DE PERSONAS
-- Limpiar auto-referencias primero
-- ----------------------------------------
UPDATE Personas SET ManagerId = NULL, EnrolledBy = NULL;
DELETE FROM Personas;

-- ----------------------------------------
-- 2.13 TABLAS DE UBICACIONES DE GRUPOS
-- ----------------------------------------
DELETE FROM GroupLocations;

-- ----------------------------------------
-- 2.14 TABLA DE GRUPOS
-- Limpiar auto-referencias primero
-- ----------------------------------------
UPDATE Groups SET ParentGroupId = NULL;
DELETE FROM Groups;

-- ----------------------------------------
-- 2.15 TABLAS DE CONFIGURACION DE TENANT
-- ----------------------------------------
DELETE FROM TenantModeSettings;
DELETE FROM TenantModes;
DELETE FROM TenantGeolocationSettings;
DELETE FROM TenantBiometricSettings;

-- ----------------------------------------
-- 2.16 ELIMINAR ROLES CUSTOM (TenantId IS NOT NULL)
-- ----------------------------------------
DELETE FROM RoleHierarchies
WHERE ParentRoleKey IN (SELECT RoleKey FROM Roles WHERE TenantId IS NOT NULL)
   OR ChildRoleKey IN (SELECT RoleKey FROM Roles WHERE TenantId IS NOT NULL);

DELETE FROM Roles WHERE TenantId IS NOT NULL;

-- ----------------------------------------
-- 2.18 ELIMINAR DEFINICIONES DE TIPOS DE GRUPO CUSTOM
-- ----------------------------------------
DELETE FROM GroupTypeDefinitions WHERE IsSystemDefault = 0 OR IsSystemDefault IS NULL;

-- ----------------------------------------
-- 2.19 TABLA DE TENANTS
-- ----------------------------------------
DELETE FROM Tenants;

COMMIT;

-- ============================================
-- PASO 3: REHABILITAR FOREIGN KEYS
-- El PRAGMA va DESPUES del COMMIT, por lo mismo que el OFF va antes del BEGIN.
-- ============================================
PRAGMA foreign_keys = ON;

-- ============================================
-- PASO 4: VERIFICACION
-- ============================================

-- Tablas que deben estar VACIAS
SELECT '=== TABLAS VACIAS (esperado: 0 registros) ===' AS Info;
SELECT 'Tenants: ' || COUNT(*) FROM Tenants;
SELECT 'Personas: ' || COUNT(*) FROM Personas;
SELECT 'PersonaRoles: ' || COUNT(*) FROM PersonaRoles;
SELECT 'Groups: ' || COUNT(*) FROM Groups;
SELECT 'GroupLocations: ' || COUNT(*) FROM GroupLocations;
SELECT 'Attendances: ' || COUNT(*) FROM Attendances;
SELECT 'AttendanceStates: ' || COUNT(*) FROM AttendanceStates;
SELECT 'AttendanceValidations: ' || COUNT(*) FROM AttendanceValidations;
SELECT 'DailyAttendanceSummaries: ' || COUNT(*) FROM DailyAttendanceSummaries;
SELECT 'Devices: ' || COUNT(*) FROM Devices;
SELECT 'Files: ' || COUNT(*) FROM Files;
SELECT 'LeaveRequests: ' || COUNT(*) FROM LeaveRequests;
SELECT 'WorkSchedules: ' || COUNT(*) FROM WorkSchedules;
SELECT 'ShiftTemplates: ' || COUNT(*) FROM ShiftTemplates;
SELECT 'ScheduleAssignments: ' || COUNT(*) FROM ScheduleAssignments;
SELECT 'PersonAuthMethods: ' || COUNT(*) FROM PersonAuthMethods;
SELECT 'PersonBiometricSettings: ' || COUNT(*) FROM PersonBiometricSettings;
SELECT 'TenantModes: ' || COUNT(*) FROM TenantModes;
SELECT 'TenantModeSettings: ' || COUNT(*) FROM TenantModeSettings;
SELECT 'TenantBiometricSettings: ' || COUNT(*) FROM TenantBiometricSettings;
SELECT 'TenantGeolocationSettings: ' || COUNT(*) FROM TenantGeolocationSettings;
SELECT 'AuditLogs: ' || COUNT(*) FROM AuditLogs;

-- Tablas que deben CONSERVAR datos
SELECT '=== TABLAS CONSERVADAS (datos del sistema) ===' AS Info;
SELECT 'Modes: ' || COUNT(*) FROM Modes;
SELECT 'Roles (sistema): ' || COUNT(*) FROM Roles WHERE TenantId IS NULL;
SELECT 'RoleHierarchies: ' || COUNT(*) FROM RoleHierarchies;
SELECT 'GroupTypeDefinitions (sistema): ' || COUNT(*) FROM GroupTypeDefinitions WHERE IsSystemDefault = 1;

SELECT '=== LIMPIEZA COMPLETADA ===' AS Info;
