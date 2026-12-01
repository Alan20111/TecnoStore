/* =============================================================
   TecnoStore · 13_HistorialDemo.sql
   Lo que una tienda acumula con el uso y que los datos demo no traen:
     - más usuarios (uno por empleado; uno dado de baja) con su último acceso
     - la bitácora de auditoría: cambios de precio, ajustes de inventario
       y cancelaciones de venta, repartidos en los últimos meses

   Se ejecuta DESPUÉS de 10_Triggers.sql (y antes de 07_Seguridad.sql).
   La auditoría es de solo lectura (trg_Auditoria_SoloLectura impide
   UPDATE y DELETE), así que el historial se agrega con INSERT y su fecha
   real; no se tocan los precios ni el stock actuales.
   ============================================================= */
USE TecnoStore;
GO
SET NOCOUNT ON;

/* ---------- 1) Usuarios de los demás empleados (contraseña 1234) ----------
   Los empleados 4 (María) y 5 (Jorge) se quedan sin usuario: con ellos se
   prueba el alta de usuarios (12_Pruebas.sql P29–P31 y la pantalla Usuarios). */
INSERT INTO Usuario (id_empleado, nombre_usuario, hash_contrasena, activo)
SELECT x.id_empleado, x.usuario, HASHBYTES('SHA2_256', '1234'), x.activo
FROM (VALUES (7, 'dflores', 1), (8, 'pruiz', 1), (9, 'rvega', 1), (11, 'hjuarez', 1),
             (12, 'vcruz', 0)) AS x (id_empleado, usuario, activo)   -- Valeria ya no trabaja aquí: baja manual
WHERE NOT EXISTS (SELECT 1 FROM Usuario u WHERE u.id_empleado = x.id_empleado);

INSERT INTO UsuarioRol (id_usuario, id_rol)
SELECT u.id_usuario, r.id_rol
FROM (VALUES ('dflores', 'Operador'), ('pruiz', 'Operador'), ('rvega', 'Supervisor'),
             ('hjuarez', 'Operador'), ('vcruz', 'Operador')) AS x (usuario, rol)
JOIN Usuario u ON u.nombre_usuario = x.usuario
JOIN Rol r ON r.nombre = x.rol
WHERE NOT EXISTS (SELECT 1 FROM UsuarioRol ur WHERE ur.id_usuario = u.id_usuario);

-- Último acceso de cada quien (horas atrás, distinto para cada uno)
UPDATE Usuario
   SET ultimo_acceso = DATEADD(MINUTE, -((id_usuario * 431) % 5000) - 30, SYSDATETIME())
 WHERE ultimo_acceso IS NULL AND activo = 1;
UPDATE Usuario SET ultimo_acceso = '2026-08-14T18:05:00' WHERE nombre_usuario = 'vcruz';
UPDATE Usuario SET intentos_fallidos = 2 WHERE nombre_usuario = 'pruiz';   -- se equivocó dos veces hoy
GO

/* ---------- 2) Bitácora de auditoría ---------- */
DECLARE @a TABLE (n INT IDENTITY, fecha DATETIME2, login_sql VARCHAR(128), usuario_app VARCHAR(40), motivo VARCHAR(200),
                  tabla VARCHAR(60), id_registro INT, antes VARCHAR(500), despues VARCHAR(500));

-- 2a) Cambios de precio: el precio de antes era menor y subió al actual (actualizaciones de lista)
INSERT INTO @a (fecha, login_sql, usuario_app, motivo, tabla, id_registro, antes, despues)
SELECT DATEADD(HOUR, -(k * 61 + 9), SYSDATETIME()),
       CASE WHEN k % 3 = 0 THEN 'tecno_admin' ELSE 'tecno_supervisor' END,
       CASE WHEN k % 3 = 0 THEN 'admin' ELSE 'csupervisor' END,
       CHOOSE(k % 4 + 1, 'Ajuste de precio por porcentaje', 'Nueva lista de precios del proveedor',
              'Fin de la promoción de temporada', 'Subió el costo de importación'),
       'Producto', p.id_producto,
       CONCAT('precio_venta=', CAST(ROUND(p.precio_venta / (1 + (k % 4 + 2) / 100.0), 0) AS DECIMAL(10, 2))),
       CONCAT('precio_venta=', p.precio_venta)
FROM (SELECT id_producto, precio_venta, costo, ROW_NUMBER() OVER (ORDER BY id_producto) AS k
      FROM Producto WHERE activo = 1) p
WHERE p.k % 2 = 1 AND ROUND(p.precio_venta / (1 + (p.k % 4 + 2) / 100.0), 0) >= p.costo;

-- 2b) Ajustes de inventario (productos sin número de serie), con su motivo
INSERT INTO @a (fecha, login_sql, usuario_app, motivo, tabla, id_registro, antes, despues)
SELECT DATEADD(HOUR, -(k * 83 + 20), SYSDATETIME()),
       'tecno_supervisor', CASE WHEN k % 2 = 0 THEN 'csupervisor' ELSE 'rvega' END,
       CHOOSE(k % 5 + 1, 'Conteo físico de fin de mes', 'Merma: producto dañado en exhibición', 'Devolución al proveedor',
              'Se encontró en la bodega de Polanco', 'Pieza usada como muestra'),
       'Producto', p.id_producto,
       CONCAT('stock_actual=', p.stock_actual - d.delta), CONCAT('stock_actual=', p.stock_actual)
FROM (SELECT id_producto, stock_actual, ROW_NUMBER() OVER (ORDER BY id_producto DESC) AS k
      FROM Producto WHERE activo = 1 AND requiere_serie = 0) p
CROSS APPLY (SELECT CHOOSE(p.k % 5 + 1, -2, 1, 3, -1, 1) AS delta) d
WHERE p.k <= 12 AND p.stock_actual - d.delta >= 0;

-- 2c) Cancelaciones de venta: lo mismo que deja trg_Venta_Auditoria
INSERT INTO @a (fecha, login_sql, usuario_app, motivo, tabla, id_registro, antes, despues)
SELECT ISNULL(v.fecha_cancelacion, DATEADD(HOUR, 3, v.fecha)), 'tecno_supervisor', 'csupervisor', v.motivo_cancelacion,
       'Venta', v.id_venta, CONCAT('estado=Completada; total=', v.total), CONCAT('estado=Cancelada; total=', v.total)
FROM Venta v
WHERE v.estado = 'Cancelada'
  AND NOT EXISTS (SELECT 1 FROM Auditoria x WHERE x.tabla = 'Venta' AND x.id_registro = v.id_venta);

-- En orden de fecha, como se habrían ido registrando
INSERT INTO Auditoria (fecha, usuario, usuario_app, motivo, tabla, operacion, id_registro, valor_anterior, valor_nuevo)
SELECT fecha, login_sql, usuario_app, motivo, tabla, 'UPDATE', id_registro, antes, despues
FROM @a ORDER BY fecha;
GO

SELECT (SELECT COUNT(*) FROM Usuario) AS usuarios, (SELECT COUNT(*) FROM Auditoria) AS movimientos_auditados;
GO
