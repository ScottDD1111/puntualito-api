-- =====================================================
-- SCRIPT DE DATOS DE PRUEBA MASIVOS - PUNTUALITO
-- SOLO PARA DESARROLLO LOCAL - NO EJECUTAR EN PROD
-- =====================================================

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

USE PuntualitoDB;
GO

-- Verificar si ya existen datos de prueba
IF EXISTS (SELECT 1 FROM Tenants WHERE TenantCode = 'ACME-TEST')
BEGIN
    PRINT 'DATOS DE PRUEBA YA EXISTEN. Abortando...';
    RETURN;
END
GO

PRINT '=== INICIANDO SEED DE DATOS DE PRUEBA ===';
GO

-- =====================================================
-- 1. TENANT
-- =====================================================
DECLARE @TenantId UNIQUEIDENTIFIER = NEWID();
DECLARE @Now DATETIMEOFFSET = SYSDATETIMEOFFSET();

INSERT INTO Tenants (TenantId, TenantCode, Name, Industry, Timezone, IsActive, MaxUsers, MaxPersons, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES (@TenantId, 'ACME-TEST', 'ACME Corporation (Test)', 1, 'America/Argentina/Buenos_Aires', 1, 100, 500, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'Tenant creado: ACME-TEST';

-- =====================================================
-- 2. USUARIOS (Password: Admin123!)
-- =====================================================
-- BCrypt hash de Admin123!
DECLARE @PasswordHash NVARCHAR(500) = '$2a$11$rBNqFwHK8.5YzBKqR5QVxOoLhQD5ggXKzv3RpWBjXlHqLhXKxKhXK';

-- Admin
DECLARE @AdminId UNIQUEIDENTIFIER = NEWID();
INSERT INTO Users (UserId, TenantId, Username, Email, PasswordHash, PasswordSalt, FirstName, LastName, IsActive, HasMobileAccess, ConfigurationSent, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES (@AdminId, @TenantId, 'admin.acme', 'admin@acme-test.com', @PasswordHash, '', 'Carlos', 'Admin', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED');

-- Directores
DECLARE @Dir1 UNIQUEIDENTIFIER = NEWID();
DECLARE @Dir2 UNIQUEIDENTIFIER = NEWID();
DECLARE @Dir3 UNIQUEIDENTIFIER = NEWID();

INSERT INTO Users (UserId, TenantId, Username, Email, PasswordHash, PasswordSalt, FirstName, LastName, IsActive, HasMobileAccess, ConfigurationSent, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(@Dir1, @TenantId, 'director.rrhh', 'director.rrhh@acme-test.com', @PasswordHash, '', 'Maria', 'Lopez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Dir2, @TenantId, 'director.ops', 'director.ops@acme-test.com', @PasswordHash, '', 'Juan', 'Perez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Dir3, @TenantId, 'director.ventas', 'director.ventas@acme-test.com', @PasswordHash, '', 'Ana', 'Garcia', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED');

-- Lideres
DECLARE @Lid1 UNIQUEIDENTIFIER = NEWID();
DECLARE @Lid2 UNIQUEIDENTIFIER = NEWID();
DECLARE @Lid3 UNIQUEIDENTIFIER = NEWID();
DECLARE @Lid4 UNIQUEIDENTIFIER = NEWID();
DECLARE @Lid5 UNIQUEIDENTIFIER = NEWID();
DECLARE @Lid6 UNIQUEIDENTIFIER = NEWID();

INSERT INTO Users (UserId, TenantId, Username, Email, PasswordHash, PasswordSalt, FirstName, LastName, IsActive, HasMobileAccess, ConfigurationSent, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(@Lid1, @TenantId, 'lider1', 'lider1@acme-test.com', @PasswordHash, '', 'Pedro', 'Martinez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Lid2, @TenantId, 'lider2', 'lider2@acme-test.com', @PasswordHash, '', 'Laura', 'Sanchez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Lid3, @TenantId, 'lider3', 'lider3@acme-test.com', @PasswordHash, '', 'Roberto', 'Fernandez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Lid4, @TenantId, 'lider4', 'lider4@acme-test.com', @PasswordHash, '', 'Sofia', 'Gomez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Lid5, @TenantId, 'lider5', 'lider5@acme-test.com', @PasswordHash, '', 'Diego', 'Rodriguez', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED'),
(@Lid6, @TenantId, 'lider6', 'lider6@acme-test.com', @PasswordHash, '', 'Valentina', 'Torres', 1, 1, 0, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'Usuarios creados: 1 admin, 3 directores, 6 lideres';

-- =====================================================
-- 3. ROLES (RoleId: 2=ADMIN, 3=DIRECTOR, 4=LEADER)
-- =====================================================
INSERT INTO UserRoles (UserId, RoleId, IsActive, Priority, AssignedAt, AssignedBy)
VALUES
(@AdminId, 2, 1, 100, @Now, 'SEED'),
(@Dir1, 3, 1, 80, @Now, 'SEED'),
(@Dir2, 3, 1, 80, @Now, 'SEED'),
(@Dir3, 3, 1, 80, @Now, 'SEED'),
(@Lid1, 4, 1, 60, @Now, 'SEED'),
(@Lid2, 4, 1, 60, @Now, 'SEED'),
(@Lid3, 4, 1, 60, @Now, 'SEED'),
(@Lid4, 4, 1, 60, @Now, 'SEED'),
(@Lid5, 4, 1, 60, @Now, 'SEED'),
(@Lid6, 4, 1, 60, @Now, 'SEED');

PRINT 'Roles asignados';

-- =====================================================
-- 4. DISPOSITIVO
-- =====================================================
DECLARE @DevicePhysicalId NVARCHAR(100) = 'TEST-DEVICE-001';

INSERT INTO Devices (DeviceId, TenantId, PhysicalDeviceId, Name, Description, DeviceType, IsActive, RequiresBiometric, SupportsOffline, Platform, Model, IsApproved, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES (NEWID(), @TenantId, @DevicePhysicalId, 'Tablet Test', 'Dispositivo de prueba', 'TABLET', 1, 0, 1, 'Android', 'Samsung Tab A8', 1, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'Dispositivo creado';

-- =====================================================
-- 4.5 TENANT MODES (Modos habilitados para el tenant)
-- =====================================================
INSERT INTO TenantModes (TenantId, ModeId, IsEnabled, Priority, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(@TenantId, 1, 1, 1, 0, @Now, 'SEED', @Now, 'SEED'),  -- SELF_SERVICE
(@TenantId, 2, 1, 2, 0, @Now, 'SEED', @Now, 'SEED'),  -- SUPERVISOR_ASSISTED
(@TenantId, 3, 1, 3, 0, @Now, 'SEED', @Now, 'SEED'),  -- KIOSK_MODE
(@TenantId, 4, 1, 4, 0, @Now, 'SEED', @Now, 'SEED');  -- QR_MODE

PRINT 'TenantModes habilitados: 4';

-- =====================================================
-- 4.6 TENANT BIOMETRIC SETTINGS
-- =====================================================
INSERT INTO TenantBiometricSettings (TenantId, FacialRecognitionThreshold, DeviceBiometricThreshold, PinFallbackEnabled, RequirePhotoEvidence, AllowCustomThresholdsByPerson, MinAllowedThreshold, MaxAllowedThreshold, BiometricRetryLimit, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES (@TenantId, 0.80, 0.80, 1, 0, 0, 0.60, 0.95, 3, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'TenantBiometricSettings creado';

-- =====================================================
-- 4.7 TENANT GEOLOCATION SETTINGS
-- =====================================================
INSERT INTO TenantGeolocationSettings (TenantId, DefaultRadiusMeters, StrictValidation, AllowCustomRadiusByGroup, MinAllowedRadius, MaxAllowedRadius, RequireGeoValidation, GeoAccuracyThreshold, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES (@TenantId, 100, 0, 1, 50, 500, 1, 50, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'TenantGeolocationSettings creado';

-- =====================================================
-- 5. GRUPOS
-- =====================================================
DECLARE @GroupType UNIQUEIDENTIFIER;
SELECT TOP 1 @GroupType = GroupTypeDefinitionId FROM GroupTypeDefinitions WHERE TypeKey = 'EQUIPO';
IF @GroupType IS NULL SELECT TOP 1 @GroupType = GroupTypeDefinitionId FROM GroupTypeDefinitions;

-- Departamentos
DECLARE @DeptRRHH UNIQUEIDENTIFIER = NEWID();
DECLARE @DeptOps UNIQUEIDENTIFIER = NEWID();
DECLARE @DeptVentas UNIQUEIDENTIFIER = NEWID();

INSERT INTO Groups (GroupId, TenantId, Name, GroupTypeDefinitionId, ParentGroupId, DirectorUserId, LeaderUserId, ModeKey, IsActive, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(@DeptRRHH, @TenantId, 'Recursos Humanos', @GroupType, NULL, @Dir1, NULL, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@DeptOps, @TenantId, 'Operaciones', @GroupType, NULL, @Dir2, NULL, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@DeptVentas, @TenantId, 'Ventas', @GroupType, NULL, @Dir3, NULL, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED');

-- Equipos
DECLARE @Team1 UNIQUEIDENTIFIER = NEWID();
DECLARE @Team2 UNIQUEIDENTIFIER = NEWID();
DECLARE @Team3 UNIQUEIDENTIFIER = NEWID();
DECLARE @Team4 UNIQUEIDENTIFIER = NEWID();
DECLARE @Team5 UNIQUEIDENTIFIER = NEWID();
DECLARE @Team6 UNIQUEIDENTIFIER = NEWID();

INSERT INTO Groups (GroupId, TenantId, Name, GroupTypeDefinitionId, ParentGroupId, DirectorUserId, LeaderUserId, ModeKey, IsActive, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(@Team1, @TenantId, 'Equipo Reclutamiento', @GroupType, @DeptRRHH, @Dir1, @Lid1, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@Team2, @TenantId, 'Equipo Nominas', @GroupType, @DeptRRHH, @Dir1, @Lid2, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@Team3, @TenantId, 'Equipo Logistica', @GroupType, @DeptOps, @Dir2, @Lid3, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@Team4, @TenantId, 'Equipo Almacen', @GroupType, @DeptOps, @Dir2, @Lid4, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@Team5, @TenantId, 'Equipo Ventas Norte', @GroupType, @DeptVentas, @Dir3, @Lid5, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED'),
(@Team6, @TenantId, 'Equipo Ventas Sur', @GroupType, @DeptVentas, @Dir3, @Lid6, 'SELF_SERVICE', 1, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'Grupos creados: 3 departamentos, 6 equipos';

-- =====================================================
-- 6. UBICACIONES
-- =====================================================
INSERT INTO GroupLocations (LocationId, TenantId, GroupId, Name, Description, Latitude, Longitude, RadiusMeters, IsActive, IsDefault, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
VALUES
(NEWID(), @TenantId, @DeptRRHH, 'Oficina Central', 'Edificio principal', -34.603722, -58.381592, 100, 1, 1, 0, @Now, 'SEED', @Now, 'SEED'),
(NEWID(), @TenantId, @DeptOps, 'Centro Distribucion', 'Almacen principal', -34.615000, -58.390000, 200, 1, 1, 0, @Now, 'SEED', @Now, 'SEED'),
(NEWID(), @TenantId, @DeptVentas, 'Oficina Comercial', 'Ventas', -34.600000, -58.375000, 100, 1, 1, 0, @Now, 'SEED', @Now, 'SEED');

PRINT 'Ubicaciones creadas';

-- =====================================================
-- 7. PERSONAS (50)
-- =====================================================
DECLARE @Teams TABLE (Idx INT, TeamId UNIQUEIDENTIFIER);
INSERT INTO @Teams VALUES (1, @Team1), (2, @Team2), (3, @Team3), (4, @Team4), (5, @Team5), (6, @Team6);

DECLARE @Names TABLE (Idx INT IDENTITY(1,1), FName NVARCHAR(50), LName NVARCHAR(50));
INSERT INTO @Names (FName, LName) VALUES
('Alejandro','Alvarez'),('Beatriz','Benitez'),('Camila','Castro'),('Daniel','Diaz'),('Elena','Espinoza'),
('Fernando','Flores'),('Gabriela','Gonzalez'),('Hugo','Hernandez'),('Isabel','Ibarra'),('Jorge','Juarez'),
('Karina','Klein'),('Lucas','Luna'),('Mariana','Molina'),('Nicolas','Navarro'),('Olivia','Ortiz'),
('Pablo','Paz'),('Romina','Quintero'),('Sebastian','Ramirez'),('Teresa','Silva'),('Victor','Vargas'),
('Ximena','Acosta'),('Yolanda','Bravo'),('Zoe','Campos'),('Andres','Delgado'),('Barbara','Escobar'),
('Carlos','Figueroa'),('Diana','Guzman'),('Eduardo','Herrera'),('Florencia','Ibanez'),('Gonzalo','Jaramillo'),
('Helena','Krause'),('Ivan','Lombardi'),('Julia','Mendez'),('Kevin','Nunez'),('Lucia','Oliva'),
('Marcos','Paredes'),('Natalia','Quiroga'),('Oscar','Rios'),('Patricia','Soto'),('Quentin','Tapia'),
('Renata','Uribe'),('Santiago','Valdez'),('Tamara','Weil'),('Ulises','Ximeno'),('Valeria','Yanez'),
('Walter','Zambrano'),('Ximena','Aguirre'),('Yago','Bustos'),('Zara','Cordero'),('Adrian','Duarte');

DECLARE @Positions TABLE (Idx INT IDENTITY(1,1), Pos NVARCHAR(50));
INSERT INTO @Positions VALUES ('Analista'),('Asistente'),('Coordinador'),('Especialista'),('Ejecutivo'),('Operador'),('Tecnico'),('Vendedor');

-- Tabla temporal para guardar PersonIds
DECLARE @PersonsCreated TABLE (PersonId UNIQUEIDENTIFIER, TeamId UNIQUEIDENTIFIER);

DECLARE @i INT = 1;
WHILE @i <= 50
BEGIN
    DECLARE @PersonId UNIQUEIDENTIFIER = NEWID();
    DECLARE @TeamIdx INT = ((@i - 1) % 6) + 1;
    DECLARE @TeamId UNIQUEIDENTIFIER;
    SELECT @TeamId = TeamId FROM @Teams WHERE Idx = @TeamIdx;

    DECLARE @FN NVARCHAR(50), @LN NVARCHAR(50), @Pos NVARCHAR(50);
    SELECT @FN = FName, @LN = LName FROM @Names WHERE Idx = @i;
    SELECT @Pos = Pos FROM @Positions WHERE Idx = ((@i - 1) % 8) + 1;

    INSERT INTO Persons (PersonId, TenantId, GroupId, DocumentNumber, FirstName, LastName, Position, IsActive, EnrollmentStatus, EnrollmentMethod, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
    VALUES (@PersonId, @TenantId, @TeamId, CONCAT('DNI', FORMAT(20000000 + @i, 'D8')), @FN, @LN, @Pos, 1, 1, 'SEED', 0, @Now, 'SEED', @Now, 'SEED');

    INSERT INTO @PersonsCreated VALUES (@PersonId, @TeamId);

    SET @i = @i + 1;
END

PRINT 'Personas creadas: 50';

-- =====================================================
-- 8. ASISTENCIAS (30 dias)
-- =====================================================
DECLARE @StartDate DATE = DATEADD(DAY, -30, GETDATE());
DECLARE @EndDate DATE = GETDATE();
DECLARE @CurrentDate DATE = @StartDate;
DECLARE @AttCount INT = 0;

WHILE @CurrentDate <= @EndDate
BEGIN
    -- Solo dias laborables
    IF DATEPART(WEEKDAY, @CurrentDate) NOT IN (1, 7) -- No Domingo(1) ni Sabado(7)
    BEGIN
        -- Cursor para cada persona
        DECLARE person_cursor CURSOR FOR SELECT PersonId, TeamId FROM @PersonsCreated;
        DECLARE @PId UNIQUEIDENTIFIER, @TId UNIQUEIDENTIFIER;

        OPEN person_cursor;
        FETCH NEXT FROM person_cursor INTO @PId, @TId;

        WHILE @@FETCH_STATUS = 0
        BEGIN
            -- Check-in (8:00 - 8:30)
            DECLARE @CheckInTime DATETIME = DATEADD(MINUTE, 480 + ABS(CHECKSUM(NEWID())) % 30, CAST(@CurrentDate AS DATETIME));

            INSERT INTO Attendances (AttendanceId, ClientGeneratedId, TenantId, PersonId, GroupId, PhysicalDeviceId, ModeId, AttendanceType, Status, AuthenticationMethod, Timestamp, GeoLat, GeoLng, GeoAccuracy, IsGeoValid, GeoRadiusUsed, GeoDistanceMeters, BiometricConfidence, BiometricThresholdUsed, BiometricPassed, SyncedAt, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
            VALUES (NEWID(), NEWID(), @TenantId, @PId, @TId, @DevicePhysicalId, 1, 1, 0, 1, @CheckInTime, -34.603722, -58.381592, 10.0, 1, 100, ABS(CHECKSUM(NEWID())) % 50, 0.95, 0.80, 1, @CheckInTime, 0, @Now, 'SEED', @Now, 'SEED');

            -- Check-out (17:00 - 17:30)
            DECLARE @CheckOutTime DATETIME = DATEADD(MINUTE, 1020 + ABS(CHECKSUM(NEWID())) % 30, CAST(@CurrentDate AS DATETIME));

            INSERT INTO Attendances (AttendanceId, ClientGeneratedId, TenantId, PersonId, GroupId, PhysicalDeviceId, ModeId, AttendanceType, Status, AuthenticationMethod, Timestamp, GeoLat, GeoLng, GeoAccuracy, IsGeoValid, GeoRadiusUsed, GeoDistanceMeters, BiometricConfidence, BiometricThresholdUsed, BiometricPassed, SyncedAt, Archived, Created, CreatedBy, LastModified, LastModifiedBy)
            VALUES (NEWID(), NEWID(), @TenantId, @PId, @TId, @DevicePhysicalId, 1, 2, 0, 1, @CheckOutTime, -34.603722, -58.381592, 10.0, 1, 100, ABS(CHECKSUM(NEWID())) % 50, 0.95, 0.80, 1, @CheckOutTime, 0, @Now, 'SEED', @Now, 'SEED');

            SET @AttCount = @AttCount + 2;

            FETCH NEXT FROM person_cursor INTO @PId, @TId;
        END

        CLOSE person_cursor;
        DEALLOCATE person_cursor;
    END

    SET @CurrentDate = DATEADD(DAY, 1, @CurrentDate);
END

PRINT CONCAT('Asistencias creadas: ', @AttCount);

-- =====================================================
-- RESUMEN
-- =====================================================
PRINT '================================================';
PRINT '=== DATOS DE PRUEBA INSERTADOS ===';
PRINT '================================================';
PRINT 'Tenant: ACME Corporation (ACME-TEST)';
PRINT '';
PRINT 'CREDENCIALES:';
PRINT '  Admin: admin@acme-test.com';
PRINT '  Directores: director.rrhh/ops/ventas@acme-test.com';
PRINT '  Lideres: lider1..6@acme-test.com';
PRINT '  Password: Admin123!';
PRINT '';
PRINT 'DATOS:';
PRINT '  - 10 usuarios (1 admin, 3 directores, 6 lideres)';
PRINT '  - 9 grupos (3 dptos + 6 equipos)';
PRINT '  - 50 personas';
PRINT '  - ~2000 asistencias (30 dias)';
PRINT '================================================';
GO
