-- ============================================
-- SCRIPT: clear-database.sql
-- Vacia todas las tablas de datos transaccionales
-- de manera segura, respetando foreign keys
--
-- Compatible con: SQL Server
-- Para SQLite usar: clear-database-sqlite.sql
--
-- NOTA (2026-10-12): el sistema de permisos se saco del producto, asi que las cinco tablas
-- RolePermissions, Permissions, PermissionCategories, Scopes y UserCreationRules YA NO EXISTEN.
-- Este script las borraba y las contaba, y moria con Msg 208 "Invalid object name" contra
-- cualquier base ya migrada. Peor: moria EN EL MEDIO —en el paso 2.16— dejando la base a medio
-- limpiar, porque no hay transaccion que envuelva todo. Se sacaron esas referencias.
-- El paso 2.17 era entero sobre permisos y desaparecio; la numeracion salta de 2.16 a 2.18.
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
--   En SSMS o Azure Data Studio, conectarse a la BD y ejecutar
--   el script completo. El script mostrara el progreso y
--   verificacion final de la limpieza.
--
-- ADVERTENCIA:
--   Este script ELIMINA DATOS de forma irreversible.
--   Asegurese de tener un backup antes de ejecutar.
-- ============================================

-- ============================================
-- PASO 0: SET OPTIONS
--
-- SIN ESTO EL SCRIPT FALLA. Varias tablas de este esquema tienen indices
-- FILTRADOS, y SQL Server exige QUOTED_IDENTIFIER ON para cualquier DELETE o
-- UPDATE sobre ellas. Cada sesion de sqlcmd arranca con esa opcion en OFF.
--
-- Comprobado el 2026-10-12 corriendo el script dentro de una transaccion: el
-- DELETE FROM Attendances moria con
--     Msg 1934 - DELETE failed because the following SET options have
--                incorrect settings: 'QUOTED_IDENTIFIER'
-- y sqlcmd NO aborta por defecto, asi que el script seguia de largo y borraba
-- todo lo demas. Resultado: filas de Attendances huerfanas apuntando a personas
-- que ya no existen, con las foreign keys deshabilitadas y nadie avisando.
-- ============================================
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

-- ============================================
-- TODO EN UNA TRANSACCION
--
-- El modo de falla que hay que evitar no es "el script falla": es "el script
-- falla A LA MITAD". Sin transaccion, un error en el paso 2.5 deja los pasos
-- 2.1 a 2.4 ya borrados, las foreign keys deshabilitadas por el paso 1 y la
-- base en un estado que nadie pidio. Con transaccion, o limpia todo o no toca
-- nada.
-- ============================================
BEGIN TRY
    BEGIN TRANSACTION;

-- ============================================
-- PASO 1: DESHABILITAR CONSTRAINTS DE FOREIGN KEYS
-- Esto permite eliminar datos en cualquier orden sin
-- preocuparse por las dependencias entre tablas
-- ============================================

-- Deshabilitar todas las foreign key constraints
EXEC sp_MSforeachtable 'ALTER TABLE ? NOCHECK CONSTRAINT ALL';

-- ============================================
-- PASO 2: ELIMINAR DATOS DE TABLAS DEPENDIENTES
-- Orden: De mayor dependencia a menor dependencia
-- ============================================

-- ----------------------------------------
-- 2.0 TABLAS QUE EL SCRIPT NO CONOCIA
--
-- Ocho tablas de features agregadas DESPUES de que se escribio este script, que
-- no se borraban ni figuraban en la lista de conservadas. No era inocuo: el PASO 3
-- rehabilita las foreign keys con WITH CHECK, que VALIDA los datos existentes, y
-- ActivationCodes quedaba con filas apuntando a Personas ya borradas:
--     Msg 547 - The ALTER TABLE statement conflicted with the FOREIGN KEY
--               constraint "FK_ActivationCodes_Personas_PersonaId"
-- O sea que el script dejaba la base con las FK DESHABILITADAS y datos huerfanos.
--
-- NO se tocan las tablas de Hangfire (Job, JobQueue, Hash, List, Set, State,
-- Counter, AggregatedCounter, Server, Schema, JobParameter): son del scheduler,
-- no datos de empresas, y vaciarlas a mano puede romper jobs en vuelo.
-- ----------------------------------------
PRINT 'Limpiando ActivationCodes...';
DELETE FROM ActivationCodes;

PRINT 'Limpiando ApiKeyUsageLogs...';
DELETE FROM ApiKeyUsageLogs;

PRINT 'Limpiando TenantApiKeys...';
DELETE FROM TenantApiKeys;

PRINT 'Limpiando DeviceRawLogs...';
DELETE FROM DeviceRawLogs;

PRINT 'Limpiando UnmatchedDeviceLogs...';
DELETE FROM UnmatchedDeviceLogs;

PRINT 'Limpiando DirtySummaries...';
DELETE FROM DirtySummaries;

PRINT 'Limpiando HourlyRates...';
DELETE FROM HourlyRates;

PRINT 'Limpiando EmployeeCategories...';
DELETE FROM EmployeeCategories;

-- ----------------------------------------
-- 2.1 TABLAS DE VALIDACIONES Y ESTADOS
-- Estas tablas dependen de Attendances
-- ----------------------------------------
PRINT 'Limpiando AttendanceValidations...';
DELETE FROM AttendanceValidations;

PRINT 'Limpiando AttendanceStates...';
DELETE FROM AttendanceStates;

-- ----------------------------------------
-- 2.2 TABLAS DE ASISTENCIA
-- Depende de: Personas, Groups, Tenants, Devices
-- ----------------------------------------
PRINT 'Limpiando Attendances...';
DELETE FROM Attendances;

-- ----------------------------------------
-- 2.3 TABLAS DE RESUMENES DIARIOS
-- Depende de: Personas, Tenants, ShiftTemplates
-- ----------------------------------------
PRINT 'Limpiando DailyAttendanceSummaries...';
DELETE FROM DailyAttendanceSummaries;

-- ----------------------------------------
-- 2.4 TABLAS DE ASIGNACIONES DE HORARIOS
-- Depende de: ShiftTemplates, Groups, Personas, Tenants
-- ----------------------------------------
PRINT 'Limpiando ScheduleAssignments...';
DELETE FROM ScheduleAssignments;

-- ----------------------------------------
-- 2.5 TABLAS DE PLANTILLAS DE TURNOS
-- Depende de: Tenants
-- ----------------------------------------
PRINT 'Limpiando ShiftTemplates...';
DELETE FROM ShiftTemplates;

-- ----------------------------------------
-- 2.6 TABLAS DE SOLICITUDES Y HORARIOS LEGACY
-- Depende de: Personas, Tenants
-- ----------------------------------------
PRINT 'Limpiando LeaveRequests...';
DELETE FROM LeaveRequests;

PRINT 'Limpiando WorkSchedules...';
DELETE FROM WorkSchedules;

-- ----------------------------------------
-- 2.7 TABLAS DE CONFIGURACION DE PERSONAS
-- Depende de: Personas, Tenants
-- ----------------------------------------
PRINT 'Limpiando PersonAuthMethods...';
DELETE FROM PersonAuthMethods;

PRINT 'Limpiando PersonBiometricSettings...';
DELETE FROM PersonBiometricSettings;

-- ----------------------------------------
-- 2.8 TABLA DE ROLES DE PERSONAS
-- Esta es la tabla intermedia entre Personas y Roles
-- Solo eliminamos los registros, no los roles del sistema
-- Depende de: Personas, Roles
-- ----------------------------------------
PRINT 'Limpiando PersonaRoles...';
DELETE FROM PersonaRoles;

-- ----------------------------------------
-- 2.9 TABLA DE DISPOSITIVOS
-- Depende de: Personas (AssignedPersonaId), Tenants
-- Debe limpiarse antes de Personas por la relacion 1:1
-- ----------------------------------------
PRINT 'Limpiando Devices...';
DELETE FROM Devices;

-- ----------------------------------------
-- 2.10 TABLA DE ARCHIVOS
-- Depende de: Tenants
-- ----------------------------------------
PRINT 'Limpiando Files...';
DELETE FROM Files;

-- ----------------------------------------
-- 2.11 TABLA DE LOGS DE AUDITORIA
-- Depende de: Personas, Tenants
-- Se limpia para evitar referencias huerfanas
-- ----------------------------------------
PRINT 'Limpiando AuditLogs...';
DELETE FROM AuditLogs;

-- ----------------------------------------
-- 2.12 TABLA DE PERSONAS
-- Depende de: Tenants, Groups, Roles (via PersonaRoles)
-- Tiene auto-referencia: ManagerId, EnrolledBy
-- ----------------------------------------
PRINT 'Limpiando Personas...';
-- Primero limpiar auto-referencias
UPDATE Personas SET ManagerId = NULL, EnrolledBy = NULL;
DELETE FROM Personas;

-- ----------------------------------------
-- 2.13 TABLAS DE UBICACIONES DE GRUPOS
-- Depende de: Groups, Tenants
-- ----------------------------------------
PRINT 'Limpiando GroupLocations...';
DELETE FROM GroupLocations;

-- ----------------------------------------
-- 2.14 TABLA DE GRUPOS
-- Depende de: Tenants, GroupTypeDefinitions, Personas (Director/Leader)
-- Tiene auto-referencia: ParentGroupId
-- ----------------------------------------
PRINT 'Limpiando Groups...';
-- Primero limpiar auto-referencias y referencias a Personas.
--
-- DirectorPersonaId NO esta en esta lista, y no es un olvido: la columna es NOT NULL
-- en el esquema actual, asi que ponerla en NULL fallaba con
--     Msg 515 - Cannot insert the value NULL into column 'DirectorPersonaId'
-- Este UPDATE nunca funciono. Nadie se habia enterado porque sqlcmd no aborta por
-- defecto y el script seguia de largo.
--
-- No hace falta limpiarla igual: el PASO 1 deshabilito todas las foreign keys, asi
-- que las filas de Groups se pueden borrar aunque apunten a Personas ya borradas.
UPDATE Groups SET ParentGroupId = NULL, LeaderPersonaId = NULL WHERE 1=1;
-- Nota: Si DirectorPersonaId es requerido, debemos eliminar directamente
DELETE FROM Groups;

-- ----------------------------------------
-- 2.15 TABLAS DE CONFIGURACION DE TENANT
-- Dependen de: TenantModes, Tenants, Modes
-- Orden: TenantModeSettings primero, luego TenantModes
-- ----------------------------------------
PRINT 'Limpiando TenantModeSettings...';
DELETE FROM TenantModeSettings;

PRINT 'Limpiando TenantModes...';
DELETE FROM TenantModes;

PRINT 'Limpiando TenantGeolocationSettings...';
DELETE FROM TenantGeolocationSettings;

PRINT 'Limpiando TenantBiometricSettings...';
DELETE FROM TenantBiometricSettings;

-- ----------------------------------------
-- 2.16 ELIMINAR ROLES CUSTOM (TenantId IS NOT NULL)
-- Los roles del sistema (TenantId IS NULL) se conservan
-- ----------------------------------------
PRINT 'Limpiando RoleHierarchies de roles custom...';
DELETE FROM RoleHierarchies
WHERE ParentRoleKey IN (SELECT RoleKey FROM Roles WHERE TenantId IS NOT NULL)
   OR ChildRoleKey IN (SELECT RoleKey FROM Roles WHERE TenantId IS NOT NULL);

PRINT 'Limpiando Roles custom (TenantId IS NOT NULL)...';
DELETE FROM Roles WHERE TenantId IS NOT NULL;

-- ----------------------------------------
-- 2.18 ELIMINAR DEFINICIONES DE TIPOS DE GRUPO CUSTOM
-- Las definiciones del sistema (IsSystemDefault = 1) se conservan
-- ----------------------------------------
PRINT 'Limpiando GroupTypeDefinitions custom...';
DELETE FROM GroupTypeDefinitions WHERE IsSystemDefault = 0 OR IsSystemDefault IS NULL;

-- ----------------------------------------
-- 2.19 TABLA DE TENANTS
-- Es la tabla padre de casi todas las demas
-- Se elimina al final
-- ----------------------------------------
PRINT 'Limpiando Tenants...';
DELETE FROM Tenants;

-- ============================================
-- PASO 3: REHABILITAR CONSTRAINTS DE FOREIGN KEYS
-- Restauramos la integridad referencial
-- ============================================
PRINT 'Rehabilitando foreign key constraints...';
EXEC sp_MSforeachtable 'ALTER TABLE ? WITH CHECK CHECK CONSTRAINT ALL';

    COMMIT TRANSACTION;
    PRINT 'Limpieza confirmada (COMMIT).';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
    BEGIN
        ROLLBACK TRANSACTION;
        PRINT 'ERROR: se deshizo TODO. La base quedo como estaba.';
    END

    -- Re-lanzar para que quien lo corra vea el error de verdad y no un PRINT
    -- optimista. El bug original era justamente que el error pasaba inadvertido.
    --
    -- El punto y coma ADELANTE no es un tipeo: THROW exige que la sentencia previa
    -- termine en ';' y la de arriba es un END, que no lo lleva. Sin eso, el batch
    -- entero no compila ("Incorrect syntax near 'THROW'") y el script no corre.
    ;THROW;
END CATCH

-- ============================================
-- PASO 4: VERIFICACION
-- Muestra el conteo de registros en cada tabla
-- para confirmar que la limpieza fue exitosa
-- ============================================
PRINT '';
PRINT '============================================';
PRINT 'VERIFICACION DE LIMPIEZA';
PRINT '============================================';

-- Tablas que deben estar VACIAS (datos transaccionales)
SELECT 'TABLAS VACIAS (esperado: 0 registros)' AS Categoria;
SELECT 'Tenants' AS Tabla, COUNT(*) AS Registros FROM Tenants
UNION ALL SELECT 'Personas', COUNT(*) FROM Personas
UNION ALL SELECT 'PersonaRoles', COUNT(*) FROM PersonaRoles
UNION ALL SELECT 'Groups', COUNT(*) FROM Groups
UNION ALL SELECT 'GroupLocations', COUNT(*) FROM GroupLocations
UNION ALL SELECT 'Attendances', COUNT(*) FROM Attendances
UNION ALL SELECT 'AttendanceStates', COUNT(*) FROM AttendanceStates
UNION ALL SELECT 'AttendanceValidations', COUNT(*) FROM AttendanceValidations
UNION ALL SELECT 'DailyAttendanceSummaries', COUNT(*) FROM DailyAttendanceSummaries
UNION ALL SELECT 'Devices', COUNT(*) FROM Devices
UNION ALL SELECT 'Files', COUNT(*) FROM Files
UNION ALL SELECT 'LeaveRequests', COUNT(*) FROM LeaveRequests
UNION ALL SELECT 'WorkSchedules', COUNT(*) FROM WorkSchedules
UNION ALL SELECT 'ShiftTemplates', COUNT(*) FROM ShiftTemplates
UNION ALL SELECT 'ScheduleAssignments', COUNT(*) FROM ScheduleAssignments
UNION ALL SELECT 'PersonAuthMethods', COUNT(*) FROM PersonAuthMethods
UNION ALL SELECT 'PersonBiometricSettings', COUNT(*) FROM PersonBiometricSettings
UNION ALL SELECT 'TenantModes', COUNT(*) FROM TenantModes
UNION ALL SELECT 'TenantModeSettings', COUNT(*) FROM TenantModeSettings
UNION ALL SELECT 'TenantBiometricSettings', COUNT(*) FROM TenantBiometricSettings
UNION ALL SELECT 'TenantGeolocationSettings', COUNT(*) FROM TenantGeolocationSettings
UNION ALL SELECT 'AuditLogs', COUNT(*) FROM AuditLogs;

-- Tablas que deben CONSERVAR datos (configuracion del sistema)
PRINT '';
SELECT 'TABLAS CONSERVADAS (datos del sistema)' AS Categoria;
SELECT 'Modes' AS Tabla, COUNT(*) AS Registros FROM Modes
UNION ALL SELECT 'Roles (sistema)', COUNT(*) FROM Roles WHERE TenantId IS NULL
UNION ALL SELECT 'RoleHierarchies', COUNT(*) FROM RoleHierarchies
UNION ALL SELECT 'GroupTypeDefinitions (sistema)', COUNT(*) FROM GroupTypeDefinitions WHERE IsSystemDefault = 1;

PRINT '';
PRINT '============================================';
PRINT 'LIMPIEZA COMPLETADA';
PRINT '============================================';
GO
