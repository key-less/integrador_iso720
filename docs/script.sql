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

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categorias_Nombre] ON [Categorias] ([Nombre]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Clientes_NombreCompleto_Email_IsActive] ON [Clientes] ([NombreCompleto], [Email], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Clientes_NumeroDocumento] ON [Clientes] ([NumeroDocumento]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CuentasPorCobrar_ClienteId] ON [CuentasPorCobrar] ([ClienteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CuentasPorCobrar_FacturaId] ON [CuentasPorCobrar] ([FacturaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DetalleVentas_ProductoId] ON [DetalleVentas] ([ProductoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DetalleVentas_VentaId] ON [DetalleVentas] ([VentaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Facturas_NumeroFactura] ON [Facturas] ([NumeroFactura]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Facturas_VentaId] ON [Facturas] ([VentaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Inventarios_ProductoId] ON [Inventarios] ([ProductoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Productos_CategoriaId] ON [Productos] ([CategoriaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Productos_CodigoSKU] ON [Productos] ([CodigoSKU]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Productos_Nombre_CategoriaId_IsActive] ON [Productos] ([Nombre], [CategoriaId], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Nombre] ON [Roles] ([Nombre]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_Email] ON [Usuarios] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Usuarios_RolId] ON [Usuarios] ([RolId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Ventas_ClienteId] ON [Ventas] ([ClienteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Ventas_NumeroVenta] ON [Ventas] ([NumeroVenta]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Ventas_UsuarioId] ON [Ventas] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261001011057_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261001011057_InitialCreate', N'10.0.12');
END;

COMMIT;
GO

