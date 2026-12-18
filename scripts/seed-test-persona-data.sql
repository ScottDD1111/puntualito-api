-- =====================================================
-- SCRIPT DE DATOS DE PRUEBA - PUNTUALITO
-- Tenant: TEST_PERSONA - Empresa Test Persona
-- Fecha: 2026-01-28
-- =====================================================

-- Este script crea datos de prueba para verificar el flujo completo
-- del sistema Puntualito con el modelo unificado de Persona.

-- IMPORTANTE: El Tenant y Admin se crean via API (POST /api/tenants)
-- Este script solo crea los datos adicionales.

-- =====================================================
-- IDS GENERADOS:
-- =====================================================
-- TENANT_ID:    2b136e8e-966a-4125-80a8-8072df1ef184
-- ADMIN_ID:     91d0726f-caea-4aab-af65-8211707e7db2
-- DIRECTOR_ID:  7ea56ad0-5111-4090-97cb-be62b2abb341
-- GROUP_ID:     a1ef337f-3e6f-491f-8b9f-9bf603efbeee
-- LEADER_ID:    97546253-e645-491d-b5d7-2631eba246e4
-- WORKER_ID:    5cb1dd50-4aa6-4649-b53a-62d634d3164a
-- LOCATION_ID:  5fc0aa5c-0064-4037-82a4-58390cf27b02
-- =====================================================

SET QUOTED_IDENTIFIER ON;
GO

-- 1. CREAR DIRECTOR (sin credenciales, solo para asignar al grupo)
INSERT INTO Personas (
    PersonaId, TenantId, GroupId, FirstName, LastName, DocumentNumber, Position,
    HasCredentials, CanMarkOwnAttendance, HasMobileAccess, IsActive,
    EnrollmentStatus, EnrollmentMethod, Locale, Timezone, EmploymentType,
    ConfigurationSent, Archived, Created, LastModified
)
VALUES (
    '7ea56ad0-5111-4090-97cb-be62b2abb341',
    '2b136e8e-966a-4125-80a8-8072df1ef184',
    NULL,
    'Director',
    'Self Service',
    'DIR001',
    'Director de Grupo',
    0,
    0,
    0,
    1,
    0,
    '',
    'es-AR',
    'America/Argentina/Buenos_Aires',
    'FULL_TIME',
    0,
    0,
    GETUTCDATE(),
    GETUTCDATE()
);
GO

-- Asignar rol DIRECTOR
INSERT INTO PersonaRoles (PersonaRoleId, PersonaId, RoleId, IsActive, Priority, AssignedAt, AssignedBy, Archived, Created, LastModified)
VALUES (NEWID(), '7ea56ad0-5111-4090-97cb-be62b2abb341', 3, 1, 100, GETUTCDATE(), 'SYSTEM_TEST_DATA', 0, GETUTCDATE(), GETUTCDATE());
GO

-- 2. CREAR GRUPO SELF_SERVICE
INSERT INTO Groups (
    GroupId, TenantId, Name, GroupTypeDefinitionId, ParentGroupId,
    DirectorPersonaId, LeaderPersonaId, ModeKey, IsActive,
    Archived, Created, LastModified
)
VALUES (
    'a1ef337f-3e6f-491f-8b9f-9bf603efbeee',
    '2b136e8e-966a-4125-80a8-8072df1ef184',
    'Grupo Self Service Test',
    'C6BF5916-95CA-439E-9FF1-17AFB1C61488',  -- EQUIPO (SystemDefault)
    NULL,
    '7ea56ad0-5111-4090-97cb-be62b2abb341',
    NULL,
    'SELF_SERVICE',
    1,
    0,
    GETUTCDATE(),
    GETUTCDATE()
);
GO

-- 3. CREAR UBICACION PARA EL GRUPO
INSERT INTO GroupLocations (
    LocationId, TenantId, GroupId, Name, Description,
    Latitude, Longitude, RadiusMeters, IsActive, IsDefault,
    Archived, Created, LastModified
)
VALUES (
    '5fc0aa5c-0064-4037-82a4-58390cf27b02',
    '2b136e8e-966a-4125-80a8-8072df1ef184',
    'a1ef337f-3e6f-491f-8b9f-9bf603efbeee',
    'Oficina Central Test',
    'Ubicacion de prueba para el grupo Self Service',
    -34.6037,   -- Buenos Aires
    -58.3816,
    200,        -- 200 metros de radio
    1,
    1,
    0,
    GETUTCDATE(),
    GETUTCDATE()
);
GO

-- 4. CREAR LEADER (con credenciales y canMarkOwnAttendance = true)
-- Password: Test123!
INSERT INTO Personas (
    PersonaId, TenantId, GroupId, FirstName, LastName, DocumentNumber, Position,
    HasCredentials, Email, PasswordHash, PasswordSalt,
    CanMarkOwnAttendance, HasMobileAccess, IsActive,
    EnrollmentStatus, EnrollmentMethod, Locale, Timezone, EmploymentType,
    ConfigurationSent, Archived, Created, LastModified
)
VALUES (
    '97546253-e645-491d-b5d7-2631eba246e4',
    '2b136e8e-966a-4125-80a8-8072df1ef184',
    'a1ef337f-3e6f-491f-8b9f-9bf603efbeee',
    'Leader',
    'Self Service',
    'LDR001',
    'Lider de Equipo',
    1,
    'leader@testpersona.com',
    'xRSJqS8Rz0on/Fxuis5+xJQenI3Jt9NzgUkZE0TnYz4=',
    'kSUEtb2tCKWUKlsdh0btPMlplKVKpK5EUx3RX6yHCkw=',
    1,  -- canMarkOwnAttendance = TRUE
    1,
    1,
    0,
    '',
    'es-AR',
    'America/Argentina/Buenos_Aires',
    'FULL_TIME',
    0,
    0,
    GETUTCDATE(),
    GETUTCDATE()
);
GO

-- Asignar rol LEADER
INSERT INTO PersonaRoles (PersonaRoleId, PersonaId, RoleId, IsActive, Priority, AssignedAt, AssignedBy, Archived, Created, LastModified)
VALUES (NEWID(), '97546253-e645-491d-b5d7-2631eba246e4', 4, 1, 100, GETUTCDATE(), 'SYSTEM_TEST_DATA', 0, GETUTCDATE(), GETUTCDATE());
GO

-- Asignar Leader al grupo
UPDATE Groups SET LeaderPersonaId = '97546253-e645-491d-b5d7-2631eba246e4' WHERE GroupId = 'a1ef337f-3e6f-491f-8b9f-9bf603efbeee';
GO

-- 5. CREAR WORKER (con credenciales y canMarkOwnAttendance = true para SELF_SERVICE)
-- Password: Test123!
INSERT INTO Personas (
    PersonaId, TenantId, GroupId, FirstName, LastName, DocumentNumber, Position,
    HasCredentials, Email, PasswordHash, PasswordSalt,
    CanMarkOwnAttendance, HasMobileAccess, IsActive,
    EnrollmentStatus, EnrollmentMethod, Locale, Timezone, EmploymentType,
    ConfigurationSent, Archived, Created, LastModified
)
VALUES (
    '5cb1dd50-4aa6-4649-b53a-62d634d3164a',
    '2b136e8e-966a-4125-80a8-8072df1ef184',
    'a1ef337f-3e6f-491f-8b9f-9bf603efbeee',
    'Worker',
    'Self Service',
    'WRK001',
    'Trabajador',
    1,  -- hasCredentials = TRUE
    'worker@testpersona.com',
    '9InTeaV9OOsZHcJ0e81kteViJcLDdYtVIX33D3dYJpA=',
    'SElbwYdkxAUbNoku58cSviQUV3Xt60fp4AYEZ58rkv4=',
    1,  -- canMarkOwnAttendance = TRUE (SELF_SERVICE)
    1,
    1,
    0,
    '',
    'es-AR',
    'America/Argentina/Buenos_Aires',
    'FULL_TIME',
    0,
    0,
    GETUTCDATE(),
    GETUTCDATE()
);
GO

-- Asignar rol WORKER
INSERT INTO PersonaRoles (PersonaRoleId, PersonaId, RoleId, IsActive, Priority, AssignedAt, AssignedBy, Archived, Created, LastModified)
VALUES (NEWID(), '5cb1dd50-4aa6-4649-b53a-62d634d3164a', 5, 1, 100, GETUTCDATE(), 'SYSTEM_TEST_DATA', 0, GETUTCDATE(), GETUTCDATE());
GO

PRINT 'Datos de prueba creados exitosamente';
GO
