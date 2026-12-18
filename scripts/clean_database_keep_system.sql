-- ============================================
-- ATENCION: ESTE SCRIPT NO FUNCIONA (2026-10-12)
--
-- Referencia tablas que NO EXISTEN en el esquema actual:
--
--   Users, UserRoles, Persons   → el esquema actual tiene Personas y PersonaRoles.
--                                 Esto es viejo, de antes del renombre, y hace que
--                                 el script muera en su PRIMER DELETE.
--   Permissions, RolePermissions → el sistema de permisos se saco del producto el
--                                 2026-10-12 y esas tablas se tiraron.
--
-- Las referencias a permisos se sacaron abajo, pero eso NO alcanza para que corra:
-- los Users/Persons siguen rotos y arreglarlos es reescribirlo contra un esquema
-- para el que nunca se escribio.
--
-- USA clear-database.sql, que hace este mismo trabajo, esta al dia con el esquema
-- y se verifico corriendolo dentro de una transaccion con rollback.
--
-- Este archivo se conserva solo por si alguien busca el historial. Si nadie lo
-- reclama, se puede borrar.
-- ============================================

-- ============================================
-- Script para limpiar BD manteniendo datos de sistema
-- Conserva: Roles, Permisos, Modos, Tipos de Grupo, SUPER_ADMIN
-- ============================================

-- IMPORTANTE: Ejecutar en orden debido a foreign keys

-- 1. Limpiar tablas de asistencia y relacionadas
DELETE FROM "AttendanceValidations";
DELETE FROM "Attendances";
DELETE FROM "AttendanceStates";

-- 2. Limpiar tablas de personas y relacionadas
DELETE FROM "LeaveRequests";
DELETE FROM "PersonAuthMethods";
DELETE FROM "PersonBiometricSettings";
DELETE FROM "Devices";
DELETE FROM "Files";
DELETE FROM "Persons";

-- 3. Limpiar tablas de grupos y relacionadas
DELETE FROM "GroupLocations";
DELETE FROM "WorkSchedules";
DELETE FROM "Groups";

-- 4. Limpiar configuraciones de tenant
DELETE FROM "TenantModeSettings";
DELETE FROM "TenantModes";
DELETE FROM "TenantGeolocationSettings";
DELETE FROM "TenantBiometricSettings";

-- 5. Limpiar usuarios excepto SUPER_ADMIN
-- Primero obtener el ID del SUPER_ADMIN
DELETE FROM "UserRoles"
WHERE "UserId" NOT IN (
    SELECT u."UserId"
    FROM "Users" u
    INNER JOIN "UserRoles" ur ON u."UserId" = ur."UserId"
    INNER JOIN "Roles" r ON ur."RoleId" = r."RoleId"
    WHERE r."RoleKey" = 'SUPER_ADMIN' AND ur."IsActive" = true
);

DELETE FROM "Users"
WHERE "UserId" NOT IN (
    SELECT u."UserId"
    FROM "Users" u
    INNER JOIN "UserRoles" ur ON u."UserId" = ur."UserId"
    INNER JOIN "Roles" r ON ur."RoleId" = r."RoleId"
    WHERE r."RoleKey" = 'SUPER_ADMIN' AND ur."IsActive" = true
);

-- 6. Limpiar tenants
DELETE FROM "Tenants";

-- 7. Limpiar logs de auditoría (opcional, descomentar si deseas)
DELETE FROM "AuditLogs";

-- ============================================
-- VERIFICACIÓN: Mostrar lo que quedó
-- ============================================
SELECT 'Roles' as tabla, COUNT(*) as registros FROM "Roles"
UNION ALL SELECT 'Modes', COUNT(*) FROM "Modes"
UNION ALL SELECT 'GroupTypeDefinitions', COUNT(*) FROM "GroupTypeDefinitions"
UNION ALL SELECT 'Users (SUPER_ADMIN)', COUNT(*) FROM "Users"
UNION ALL SELECT 'UserRoles', COUNT(*) FROM "UserRoles"
UNION ALL SELECT 'Tenants', COUNT(*) FROM "Tenants"
UNION ALL SELECT 'Groups', COUNT(*) FROM "Groups"
UNION ALL SELECT 'Persons', COUNT(*) FROM "Persons";
