IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Categorias] (
        [Id] int NOT NULL IDENTITY,
        [Nombre] nvarchar(80) NOT NULL,
        [Descripcion] nvarchar(250) NULL,
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Categorias] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Clientes] (
        [Id] int NOT NULL IDENTITY,
        [NumeroDocumento] nvarchar(20) NOT NULL,
        [TipoDocumento] nvarchar(10) NOT NULL,
        [NombreCompleto] nvarchar(150) NOT NULL,
        [RazonSocial] nvarchar(150) NULL,
        [Email] nvarchar(100) NOT NULL,
        [Telefono] nvarchar(20) NOT NULL,
        [Direccion] nvarchar(250) NULL,
        [LimiteCredito] decimal(18,2) NOT NULL DEFAULT 0.0,
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Clientes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Clientes_LimiteCredito] CHECK ([LimiteCredito] >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] int NOT NULL IDENTITY,
        [Nombre] nvarchar(50) NOT NULL,
        [Descripcion] nvarchar(200) NULL,
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Productos] (
        [Id] int NOT NULL IDENTITY,
        [CategoriaId] int NOT NULL,
        [CodigoSKU] nvarchar(30) NOT NULL,
        [Nombre] nvarchar(120) NOT NULL,
        [Descripcion] nvarchar(500) NULL,
        [PrecioUnitario] decimal(18,2) NOT NULL,
        [CostoUnitario] decimal(18,2) NOT NULL,
        [StockMinimo] int NOT NULL DEFAULT 5,
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Productos] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Productos_CostoUnitario] CHECK ([CostoUnitario] >= 0),
        CONSTRAINT [CK_Productos_PrecioUnitario] CHECK ([PrecioUnitario] >= 0),
        CONSTRAINT [CK_Productos_StockMinimo] CHECK ([StockMinimo] >= 0),
        CONSTRAINT [FK_Productos_Categorias_CategoriaId] FOREIGN KEY ([CategoriaId]) REFERENCES [Categorias] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Usuarios] (
        [Id] int NOT NULL IDENTITY,
        [RolId] int NOT NULL,
        [NombreCompleto] nvarchar(100) NOT NULL,
        [Email] nvarchar(100) NOT NULL,
        [PasswordHash] nvarchar(256) NOT NULL,
        [Telefono] nvarchar(20) NULL,
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Usuarios_Roles_RolId] FOREIGN KEY ([RolId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Inventarios] (
        [Id] int NOT NULL IDENTITY,
        [ProductoId] int NOT NULL,
        [CantidadStock] int NOT NULL DEFAULT 0,
        [CantidadReservada] int NOT NULL DEFAULT 0,
        [CantidadDisponible] AS [CantidadStock] - [CantidadReservada],
        [UbicacionAlmacen] nvarchar(50) NULL,
        [UltimaActualizacion] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [RowVersion] rowversion NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Inventarios] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Inventarios_CantidadReservada] CHECK ([CantidadReservada] >= 0),
        CONSTRAINT [CK_Inventarios_CantidadStock] CHECK ([CantidadStock] >= 0),
        CONSTRAINT [FK_Inventarios_Productos_ProductoId] FOREIGN KEY ([ProductoId]) REFERENCES [Productos] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Ventas] (
        [Id] int NOT NULL IDENTITY,
        [NumeroVenta] nvarchar(30) NOT NULL,
        [ClienteId] int NOT NULL,
        [UsuarioId] int NOT NULL,
        [FechaVenta] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [SubTotal] decimal(18,2) NOT NULL,
        [ImpuestoTotal] decimal(18,2) NOT NULL,
        [DescuentoTotal] decimal(18,2) NOT NULL DEFAULT 0.0,
        [TotalGeneral] decimal(18,2) NOT NULL,
        [EstadoVenta] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Ventas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Ventas_DescuentoTotal] CHECK ([DescuentoTotal] >= 0),
        CONSTRAINT [CK_Ventas_ImpuestoTotal] CHECK ([ImpuestoTotal] >= 0),
        CONSTRAINT [CK_Ventas_SubTotal] CHECK ([SubTotal] >= 0),
        CONSTRAINT [CK_Ventas_TotalGeneral] CHECK ([TotalGeneral] >= 0),
        CONSTRAINT [FK_Ventas_Clientes_ClienteId] FOREIGN KEY ([ClienteId]) REFERENCES [Clientes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Ventas_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [DetalleVentas] (
        [Id] int NOT NULL IDENTITY,
        [VentaId] int NOT NULL,
        [ProductoId] int NOT NULL,
        [Cantidad] int NOT NULL,
        [PrecioUnitario] decimal(18,2) NOT NULL,
        [Descuento] decimal(18,2) NOT NULL DEFAULT 0.0,
        [SubTotalLinea] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_DetalleVentas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DetalleVentas_Cantidad] CHECK ([Cantidad] > 0),
        CONSTRAINT [CK_DetalleVentas_Descuento] CHECK ([Descuento] >= 0),
        CONSTRAINT [CK_DetalleVentas_PrecioUnitario] CHECK ([PrecioUnitario] >= 0),
        CONSTRAINT [FK_DetalleVentas_Productos_ProductoId] FOREIGN KEY ([ProductoId]) REFERENCES [Productos] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetalleVentas_Ventas_VentaId] FOREIGN KEY ([VentaId]) REFERENCES [Ventas] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [Facturas] (
        [Id] int NOT NULL IDENTITY,
        [VentaId] int NOT NULL,
        [NumeroFactura] nvarchar(30) NOT NULL,
        [NCF] nvarchar(19) NULL,
        [FechaEmision] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [FechaVencimiento] datetime2 NOT NULL,
        [MontoTotal] decimal(18,2) NOT NULL,
        [MetodoPago] nvarchar(30) NOT NULL,
        [EstadoFactura] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_Facturas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Facturas_MontoTotal] CHECK ([MontoTotal] >= 0),
        CONSTRAINT [FK_Facturas_Ventas_VentaId] FOREIGN KEY ([VentaId]) REFERENCES [Ventas] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE TABLE [CuentasPorCobrar] (
        [Id] int NOT NULL IDENTITY,
        [FacturaId] int NOT NULL,
        [ClienteId] int NOT NULL,
        [MontoOriginal] decimal(18,2) NOT NULL,
        [SaldoPendiente] decimal(18,2) NOT NULL,
        [FechaVencimiento] datetime2 NOT NULL,
        [EstadoCuenta] nvarchar(20) NOT NULL,
        [UltimoPago] datetime2 NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(max) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(max) NULL,
        CONSTRAINT [PK_CuentasPorCobrar] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CuentasPorCobrar_MontoOriginal] CHECK ([MontoOriginal] >= 0),
        CONSTRAINT [CK_CuentasPorCobrar_SaldoPendiente] CHECK ([SaldoPendiente] >= 0),
        CONSTRAINT [FK_CuentasPorCobrar_Clientes_ClienteId] FOREIGN KEY ([ClienteId]) REFERENCES [Clientes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CuentasPorCobrar_Facturas_FacturaId] FOREIGN KEY ([FacturaId]) REFERENCES [Facturas] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categorias_Nombre] ON [Categorias] ([Nombre]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Clientes_NombreCompleto_Email_IsActive] ON [Clientes] ([NombreCompleto], [Email], [IsActive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Clientes_NumeroDocumento] ON [Clientes] ([NumeroDocumento]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CuentasPorCobrar_ClienteId] ON [CuentasPorCobrar] ([ClienteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CuentasPorCobrar_FacturaId] ON [CuentasPorCobrar] ([FacturaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DetalleVentas_ProductoId] ON [DetalleVentas] ([ProductoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DetalleVentas_VentaId] ON [DetalleVentas] ([VentaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Facturas_NumeroFactura] ON [Facturas] ([NumeroFactura]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Facturas_VentaId] ON [Facturas] ([VentaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Inventarios_ProductoId] ON [Inventarios] ([ProductoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Productos_CategoriaId] ON [Productos] ([CategoriaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Productos_CodigoSKU] ON [Productos] ([CodigoSKU]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Productos_Nombre_CategoriaId_IsActive] ON [Productos] ([Nombre], [CategoriaId], [IsActive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Nombre] ON [Roles] ([Nombre]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_Email] ON [Usuarios] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Usuarios_RolId] ON [Usuarios] ([RolId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Ventas_ClienteId] ON [Ventas] ([ClienteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Ventas_NumeroVenta] ON [Ventas] ([NumeroVenta]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Ventas_UsuarioId] ON [Ventas] ([UsuarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261001011057_InitialCreate', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Ventas]') AND [c].[name] = N'ModifiedBy');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [Ventas] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [Ventas] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Ventas]') AND [c].[name] = N'CreatedBy');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Ventas] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [Ventas] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    ALTER TABLE [Ventas] ADD [ClaveOperacion] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var2 sysname;
    SELECT @var2 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Usuarios]') AND [c].[name] = N'ModifiedBy');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Usuarios] DROP CONSTRAINT [' + @var2 + '];');
    ALTER TABLE [Usuarios] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var3 sysname;
    SELECT @var3 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Usuarios]') AND [c].[name] = N'CreatedBy');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Usuarios] DROP CONSTRAINT [' + @var3 + '];');
    ALTER TABLE [Usuarios] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [BloqueadoHastaUtc] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [IntentosFallidos] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var4 sysname;
    SELECT @var4 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Roles]') AND [c].[name] = N'ModifiedBy');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [Roles] DROP CONSTRAINT [' + @var4 + '];');
    ALTER TABLE [Roles] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var5 sysname;
    SELECT @var5 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Roles]') AND [c].[name] = N'CreatedBy');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Roles] DROP CONSTRAINT [' + @var5 + '];');
    ALTER TABLE [Roles] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var6 sysname;
    SELECT @var6 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Productos]') AND [c].[name] = N'ModifiedBy');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [Productos] DROP CONSTRAINT [' + @var6 + '];');
    ALTER TABLE [Productos] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var7 sysname;
    SELECT @var7 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Productos]') AND [c].[name] = N'CreatedBy');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [Productos] DROP CONSTRAINT [' + @var7 + '];');
    ALTER TABLE [Productos] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var8 sysname;
    SELECT @var8 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Inventarios]') AND [c].[name] = N'ModifiedBy');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Inventarios] DROP CONSTRAINT [' + @var8 + '];');
    ALTER TABLE [Inventarios] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var9 sysname;
    SELECT @var9 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Inventarios]') AND [c].[name] = N'CreatedBy');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [Inventarios] DROP CONSTRAINT [' + @var9 + '];');
    ALTER TABLE [Inventarios] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var10 sysname;
    SELECT @var10 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Facturas]') AND [c].[name] = N'ModifiedBy');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [Facturas] DROP CONSTRAINT [' + @var10 + '];');
    ALTER TABLE [Facturas] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var11 sysname;
    SELECT @var11 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Facturas]') AND [c].[name] = N'CreatedBy');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [Facturas] DROP CONSTRAINT [' + @var11 + '];');
    ALTER TABLE [Facturas] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var12 sysname;
    SELECT @var12 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DetalleVentas]') AND [c].[name] = N'ModifiedBy');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [DetalleVentas] DROP CONSTRAINT [' + @var12 + '];');
    ALTER TABLE [DetalleVentas] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var13 sysname;
    SELECT @var13 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DetalleVentas]') AND [c].[name] = N'CreatedBy');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [DetalleVentas] DROP CONSTRAINT [' + @var13 + '];');
    ALTER TABLE [DetalleVentas] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var14 sysname;
    SELECT @var14 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CuentasPorCobrar]') AND [c].[name] = N'ModifiedBy');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [CuentasPorCobrar] DROP CONSTRAINT [' + @var14 + '];');
    ALTER TABLE [CuentasPorCobrar] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var15 sysname;
    SELECT @var15 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CuentasPorCobrar]') AND [c].[name] = N'CreatedBy');
    IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [CuentasPorCobrar] DROP CONSTRAINT [' + @var15 + '];');
    ALTER TABLE [CuentasPorCobrar] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var16 sysname;
    SELECT @var16 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Clientes]') AND [c].[name] = N'ModifiedBy');
    IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [Clientes] DROP CONSTRAINT [' + @var16 + '];');
    ALTER TABLE [Clientes] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var17 sysname;
    SELECT @var17 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Clientes]') AND [c].[name] = N'CreatedBy');
    IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [Clientes] DROP CONSTRAINT [' + @var17 + '];');
    ALTER TABLE [Clientes] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var18 sysname;
    SELECT @var18 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Categorias]') AND [c].[name] = N'ModifiedBy');
    IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [Categorias] DROP CONSTRAINT [' + @var18 + '];');
    ALTER TABLE [Categorias] ALTER COLUMN [ModifiedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    DECLARE @var19 sysname;
    SELECT @var19 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Categorias]') AND [c].[name] = N'CreatedBy');
    IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [Categorias] DROP CONSTRAINT [' + @var19 + '];');
    ALTER TABLE [Categorias] ALTER COLUMN [CreatedBy] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    CREATE TABLE [RegistrosAuditoria] (
        [Id] int NOT NULL IDENTITY,
        [FechaUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UsuarioId] int NULL,
        [UsuarioNombre] nvarchar(256) NULL,
        [Accion] nvarchar(60) NOT NULL,
        [Entidad] nvarchar(60) NOT NULL,
        [EntidadId] nvarchar(60) NULL,
        [Detalle] nvarchar(1000) NULL,
        [DireccionIp] nvarchar(45) NULL,
        CONSTRAINT [PK_RegistrosAuditoria] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Ventas_ClaveOperacion] ON [Ventas] ([ClaveOperacion]) WHERE [ClaveOperacion] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    CREATE INDEX [IX_Facturas_FechaEmision] ON [Facturas] ([FechaEmision]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Facturas_NCF] ON [Facturas] ([NCF]) WHERE [NCF] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    CREATE INDEX [IX_RegistrosAuditoria_Entidad_EntidadId] ON [RegistrosAuditoria] ([Entidad], [EntidadId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    CREATE INDEX [IX_RegistrosAuditoria_FechaUtc] ON [RegistrosAuditoria] ([FechaUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261102134421_Parte2_SeguridadVentasAuditoria'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261102134421_Parte2_SeguridadVentasAuditoria', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    ALTER TABLE [Inventarios] DROP CONSTRAINT [CK_Inventarios_CantidadReservada];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    DECLARE @var20 sysname;
    SELECT @var20 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Inventarios]') AND [c].[name] = N'CantidadDisponible');
    IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [Inventarios] DROP CONSTRAINT [' + @var20 + '];');
    ALTER TABLE [Inventarios] DROP COLUMN [CantidadDisponible];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    DECLARE @var21 sysname;
    SELECT @var21 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Inventarios]') AND [c].[name] = N'CantidadReservada');
    IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [Inventarios] DROP CONSTRAINT [' + @var21 + '];');
    ALTER TABLE [Inventarios] DROP COLUMN [CantidadReservada];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    ALTER TABLE [Ventas] ADD [DiasCredito] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    ALTER TABLE [Ventas] ADD [MetodoPago] nvarchar(30) NOT NULL DEFAULT N'Efectivo';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    ALTER TABLE [Ventas] ADD [RowVersion] rowversion NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    ALTER TABLE [DetalleVentas] ADD [DescuentoPorcentaje] decimal(5,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE TABLE [NotasCredito] (
        [Id] int NOT NULL IDENTITY,
        [FacturaId] int NOT NULL,
        [NumeroNota] nvarchar(30) NOT NULL,
        [NCF] nvarchar(19) NULL,
        [Fecha] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [Motivo] nvarchar(200) NOT NULL,
        [Monto] decimal(18,2) NOT NULL,
        [MontoItbis] decimal(18,2) NOT NULL,
        [EsTotal] bit NOT NULL,
        [SaldoAFavor] decimal(18,2) NOT NULL,
        [UsuarioId] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_NotasCredito] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_NotasCredito_Monto] CHECK ([Monto] > 0),
        CONSTRAINT [CK_NotasCredito_MontoItbis] CHECK ([MontoItbis] >= 0),
        CONSTRAINT [CK_NotasCredito_SaldoAFavor] CHECK ([SaldoAFavor] >= 0 AND [SaldoAFavor] <= [Monto]),
        CONSTRAINT [FK_NotasCredito_Facturas_FacturaId] FOREIGN KEY ([FacturaId]) REFERENCES [Facturas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_NotasCredito_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE TABLE [Pagos] (
        [Id] int NOT NULL IDENTITY,
        [CuentaPorCobrarId] int NOT NULL,
        [Fecha] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [Monto] decimal(18,2) NOT NULL,
        [MetodoPago] nvarchar(30) NOT NULL,
        [Referencia] nvarchar(60) NULL,
        [UsuarioId] int NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_Pagos] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Pagos_Monto] CHECK ([Monto] > 0),
        CONSTRAINT [FK_Pagos_CuentasPorCobrar_CuentaPorCobrarId] FOREIGN KEY ([CuentaPorCobrarId]) REFERENCES [CuentasPorCobrar] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE TABLE [Secuencias] (
        [Id] int NOT NULL IDENTITY,
        [Clave] nvarchar(10) NOT NULL,
        [Siguiente] bigint NOT NULL,
        [Hasta] bigint NULL,
        [FechaVencimiento] datetime2 NULL,
        CONSTRAINT [PK_Secuencias] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Secuencias_Siguiente] CHECK ([Siguiente] >= 1)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE TABLE [ComprobantesElectronicos] (
        [Id] int NOT NULL IDENTITY,
        [FacturaId] int NULL,
        [NotaCreditoId] int NULL,
        [TipoEcf] nvarchar(20) NOT NULL,
        [ENcf] nvarchar(13) NOT NULL,
        [FechaVencimientoSecuencia] datetime2 NOT NULL,
        [XmlFirmado] nvarchar(max) NOT NULL,
        [CodigoSeguridad] nvarchar(6) NOT NULL,
        [FechaFirma] datetime2 NOT NULL,
        [EsResumen] bit NOT NULL,
        [EstadoDgii] nvarchar(20) NOT NULL,
        [TrackId] nvarchar(64) NULL,
        [MensajeDgii] nvarchar(500) NULL,
        [FechaRespuesta] datetime2 NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_ComprobantesElectronicos] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ComprobantesElectronicos_Origen] CHECK (([FacturaId] IS NOT NULL AND [NotaCreditoId] IS NULL) OR ([FacturaId] IS NULL AND [NotaCreditoId] IS NOT NULL)),
        CONSTRAINT [FK_ComprobantesElectronicos_Facturas_FacturaId] FOREIGN KEY ([FacturaId]) REFERENCES [Facturas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ComprobantesElectronicos_NotasCredito_NotaCreditoId] FOREIGN KEY ([NotaCreditoId]) REFERENCES [NotasCredito] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE TABLE [DetalleNotasCredito] (
        [Id] int NOT NULL IDENTITY,
        [NotaCreditoId] int NOT NULL,
        [DetalleVentaId] int NOT NULL,
        [Cantidad] int NOT NULL,
        [Importe] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_DetalleNotasCredito] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DetalleNotasCredito_Cantidad] CHECK ([Cantidad] > 0),
        CONSTRAINT [CK_DetalleNotasCredito_Importe] CHECK ([Importe] >= 0),
        CONSTRAINT [FK_DetalleNotasCredito_DetalleVentas_DetalleVentaId] FOREIGN KEY ([DetalleVentaId]) REFERENCES [DetalleVentas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetalleNotasCredito_NotasCredito_NotaCreditoId] FOREIGN KEY ([NotaCreditoId]) REFERENCES [NotasCredito] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Clave', N'FechaVencimiento', N'Hasta', N'Siguiente') AND [object_id] = OBJECT_ID(N'[Secuencias]'))
        SET IDENTITY_INSERT [Secuencias] ON;
    EXEC(N'INSERT INTO [Secuencias] ([Id], [Clave], [FechaVencimiento], [Hasta], [Siguiente])
    VALUES (1, N''E31'', ''2027-12-31T00:00:00.0000000'', CAST(5000 AS bigint), CAST(1 AS bigint)),
    (2, N''E32'', ''2027-12-31T00:00:00.0000000'', CAST(5000 AS bigint), CAST(1 AS bigint)),
    (3, N''E34'', ''2027-12-31T00:00:00.0000000'', CAST(5000 AS bigint), CAST(1 AS bigint)),
    (4, N''P'', NULL, NULL, CAST(1 AS bigint)),
    (5, N''V'', NULL, NULL, CAST(1 AS bigint)),
    (6, N''F'', NULL, NULL, CAST(1 AS bigint)),
    (7, N''NC'', NULL, NULL, CAST(1 AS bigint))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Clave', N'FechaVencimiento', N'Hasta', N'Siguiente') AND [object_id] = OBJECT_ID(N'[Secuencias]'))
        SET IDENTITY_INSERT [Secuencias] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    UPDATE v
    SET v.MetodoPago = f.MetodoPago,
        v.DiasCredito = CASE WHEN f.MetodoPago = 'Credito' THEN DATEDIFF(day, f.FechaEmision, f.FechaVencimiento) ELSE 0 END
    FROM Ventas v
    INNER JOIN Facturas f ON f.VentaId = v.Id;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    UPDATE Secuencias
    SET Siguiente = ISNULL((SELECT MAX(TRY_CAST(RIGHT(NumeroVenta, 6) AS bigint)) FROM Ventas WHERE NumeroVenta LIKE 'V-%'), 0) + 1
    WHERE Clave = 'V';

    UPDATE Secuencias
    SET Siguiente = ISNULL((SELECT MAX(TRY_CAST(RIGHT(NumeroFactura, 6) AS bigint)) FROM Facturas WHERE NumeroFactura LIKE 'F-%'), 0) + 1
    WHERE Clave = 'F';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    EXEC(N'ALTER TABLE [DetalleVentas] ADD CONSTRAINT [CK_DetalleVentas_DescuentoPorcentaje] CHECK ([DescuentoPorcentaje] >= 0 AND [DescuentoPorcentaje] <= 100)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ComprobantesElectronicos_ENcf] ON [ComprobantesElectronicos] ([ENcf]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_ComprobantesElectronicos_FacturaId] ON [ComprobantesElectronicos] ([FacturaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_ComprobantesElectronicos_NotaCreditoId] ON [ComprobantesElectronicos] ([NotaCreditoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_DetalleNotasCredito_DetalleVentaId] ON [DetalleNotasCredito] ([DetalleVentaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_DetalleNotasCredito_NotaCreditoId] ON [DetalleNotasCredito] ([NotaCreditoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_NotasCredito_FacturaId] ON [NotasCredito] ([FacturaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotasCredito_NumeroNota] ON [NotasCredito] ([NumeroNota]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_NotasCredito_UsuarioId] ON [NotasCredito] ([UsuarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE INDEX [IX_Pagos_CuentaPorCobrarId] ON [Pagos] ([CuentaPorCobrarId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Secuencias_Clave] ON [Secuencias] ([Clave]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111130604_V25_FacturacionElectronica'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111130604_V25_FacturacionElectronica', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    ALTER TABLE [Pagos] ADD [ClaveOperacion] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    ALTER TABLE [Pagos] ADD [NumeroRecibo] nvarchar(20) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    ALTER TABLE [Pagos] ADD [SaldoAnterior] decimal(18,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE TABLE [MensajesProcesados] (
        [Id] bigint NOT NULL IDENTITY,
        [EventoId] uniqueidentifier NOT NULL,
        [Tipo] nvarchar(100) NOT NULL,
        [ProcesadoEn] datetime2 NOT NULL,
        [Consumidor] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_MensajesProcesados] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE TABLE [MensajesSalida] (
        [Id] bigint NOT NULL IDENTITY,
        [EventoId] uniqueidentifier NOT NULL,
        [Tipo] nvarchar(100) NOT NULL,
        [ClaveEnrutamiento] nvarchar(100) NOT NULL,
        [Contenido] nvarchar(max) NOT NULL,
        [CreadoEn] datetime2 NOT NULL,
        [PublicadoEn] datetime2 NULL,
        [Intentos] int NOT NULL,
        [UltimoError] nvarchar(1000) NULL,
        CONSTRAINT [PK_MensajesSalida] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE TABLE [NotificacionesVenta] (
        [Id] int NOT NULL IDENTITY,
        [EventoId] uniqueidentifier NOT NULL,
        [VentaId] int NOT NULL,
        [ClienteEmail] nvarchar(256) NOT NULL,
        [Asunto] nvarchar(200) NOT NULL,
        [RutaArchivo] nvarchar(260) NOT NULL,
        [CreadaEn] datetime2 NOT NULL,
        CONSTRAINT [PK_NotificacionesVenta] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE TABLE [ResumenesVentasDiarios] (
        [Id] int NOT NULL IDENTITY,
        [Fecha] date NOT NULL,
        [Cantidad] int NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [ActualizadoEn] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ResumenesVentasDiarios] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ResumenesVentasDiarios_Cantidad] CHECK ([Cantidad] >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Clave', N'FechaVencimiento', N'Hasta', N'Siguiente') AND [object_id] = OBJECT_ID(N'[Secuencias]'))
        SET IDENTITY_INSERT [Secuencias] ON;
    EXEC(N'INSERT INTO [Secuencias] ([Id], [Clave], [FechaVencimiento], [Hasta], [Siguiente])
    VALUES (8, N''REC'', NULL, NULL, CAST(1 AS bigint))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Clave', N'FechaVencimiento', N'Hasta', N'Siguiente') AND [object_id] = OBJECT_ID(N'[Secuencias]'))
        SET IDENTITY_INSERT [Secuencias] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Pagos_ClaveOperacion] ON [Pagos] ([ClaveOperacion]) WHERE [ClaveOperacion] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE INDEX [IX_Pagos_Fecha] ON [Pagos] ([Fecha]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Pagos_NumeroRecibo] ON [Pagos] ([NumeroRecibo]) WHERE [NumeroRecibo] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MensajesProcesados_EventoId] ON [MensajesProcesados] ([EventoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE INDEX [IX_MensajesProcesados_ProcesadoEn] ON [MensajesProcesados] ([ProcesadoEn]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MensajesSalida_EventoId] ON [MensajesSalida] ([EventoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_MensajesSalida_Pendientes] ON [MensajesSalida] ([Id]) WHERE [PublicadoEn] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotificacionesVenta_EventoId] ON [NotificacionesVenta] ([EventoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE INDEX [IX_NotificacionesVenta_VentaId] ON [NotificacionesVenta] ([VentaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ResumenesVentasDiarios_Fecha] ON [ResumenesVentasDiarios] ([Fecha]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125081655_V30_Parte3'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125081655_V30_Parte3', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125161321_V31_PagoRegistrado'
)
BEGIN
    CREATE TABLE [NotificacionesPago] (
        [Id] int NOT NULL IDENTITY,
        [EventoId] uniqueidentifier NOT NULL,
        [PagoId] int NOT NULL,
        [NumeroRecibo] nvarchar(30) NOT NULL,
        [ClienteEmail] nvarchar(256) NOT NULL,
        [Asunto] nvarchar(200) NOT NULL,
        [RutaArchivo] nvarchar(260) NOT NULL,
        [CreadaEn] datetime2 NOT NULL,
        CONSTRAINT [PK_NotificacionesPago] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125161321_V31_PagoRegistrado'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotificacionesPago_EventoId] ON [NotificacionesPago] ([EventoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125161321_V31_PagoRegistrado'
)
BEGIN
    CREATE INDEX [IX_NotificacionesPago_PagoId] ON [NotificacionesPago] ([PagoId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125161321_V31_PagoRegistrado'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125161321_V31_PagoRegistrado', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126191812_V32_EmisorFactura'
)
BEGIN
    ALTER TABLE [Facturas] ADD [UsuarioEmisorId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126191812_V32_EmisorFactura'
)
BEGIN
    CREATE INDEX [IX_Facturas_UsuarioEmisorId] ON [Facturas] ([UsuarioEmisorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126191812_V32_EmisorFactura'
)
BEGIN
    ALTER TABLE [Facturas] ADD CONSTRAINT [FK_Facturas_Usuarios_UsuarioEmisorId] FOREIGN KEY ([UsuarioEmisorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126191812_V32_EmisorFactura'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126191812_V32_EmisorFactura', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [FechaRevision] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [MotivoRechazo] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [RevisadaPorId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    CREATE INDEX [IX_Ventas_RevisadaPorId] ON [Ventas] ([RevisadaPorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_Usuarios_RevisadaPorId] FOREIGN KEY ([RevisadaPorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204030304_V33_AutorizacionVentas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204030304_V33_AutorizacionVentas', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034952_V34_CierresCaja'
)
BEGIN
    CREATE TABLE [CierresCaja] (
        [Id] int NOT NULL IDENTITY,
        [Fecha] date NOT NULL,
        [CajeroId] int NOT NULL,
        [SistemaEfectivo] decimal(18,2) NOT NULL,
        [SistemaTarjeta] decimal(18,2) NOT NULL,
        [SistemaTransferencia] decimal(18,2) NOT NULL,
        [SistemaDevoluciones] decimal(18,2) NOT NULL,
        [EfectivoDeclarado] decimal(18,2) NOT NULL,
        [TarjetaDeclarado] decimal(18,2) NOT NULL,
        [TransferenciaDeclarado] decimal(18,2) NOT NULL,
        [Observacion] nvarchar(500) NULL,
        [Estado] nvarchar(20) NOT NULL,
        [FechaEnvio] datetime2 NOT NULL,
        [RevisadoPorId] int NULL,
        [FechaRevision] datetime2 NULL,
        [MotivoRechazo] nvarchar(500) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [CreatedBy] nvarchar(256) NULL,
        [ModifiedAt] datetime2 NULL,
        [ModifiedBy] nvarchar(256) NULL,
        CONSTRAINT [PK_CierresCaja] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CierresCaja_Declarado] CHECK ([EfectivoDeclarado] >= 0 AND [TarjetaDeclarado] >= 0 AND [TransferenciaDeclarado] >= 0),
        CONSTRAINT [FK_CierresCaja_Usuarios_CajeroId] FOREIGN KEY ([CajeroId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CierresCaja_Usuarios_RevisadoPorId] FOREIGN KEY ([RevisadoPorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034952_V34_CierresCaja'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CierresCaja_CajeroId_Fecha] ON [CierresCaja] ([CajeroId], [Fecha]) WHERE [Estado] <> ''Rechazado''');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034952_V34_CierresCaja'
)
BEGIN
    CREATE INDEX [IX_CierresCaja_RevisadoPorId] ON [CierresCaja] ([RevisadoPorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034952_V34_CierresCaja'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204034952_V34_CierresCaja', N'8.0.11');
END;
GO

COMMIT;
GO

