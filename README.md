# Sistema Tienda de Bolsas

Aplicación de escritorio para una tienda de bolsas y descartables del mercado. Incluye punto de venta, catálogo con fotos, inventario, compras, clientes con crédito, caja, reportes y emisión de boletas y facturas electrónicas para SUNAT.

**Autor:** David Antony Castillon Chumpitaz

---

## Tecnologías

| Capa | Herramienta |
|---|---|
| Lenguaje / plataforma | C# · .NET 10 (LTS) |
| Interfaz | WPF con MVVM (CommunityToolkit.Mvvm), tema propio |
| Base de datos | SQLite + Entity Framework Core 10 |
| Facturación electrónica | API JSON de un OSE/PSE (Nubefact), con modo simulado para pruebas |
| Ticket 80/58 mm + QR | FlowDocument de WPF + QRCoder |
| Catálogo PDF | QuestPDF |
| Reportes Excel | ClosedXML |
| Pruebas | xUnit, con SQLite en memoria |
| Instalador | Inno Setup 6 (ejecutable único, sin requerir .NET instalado) |

## Estructura de la solución

```
TiendaBolsas.slnx
├── TiendaBolsas.Core    → Entidades, enums, interfaces, DTOs y reglas de negocio puras
│                           (precios por mayor, IGV, validación de RUC/DNI, reglas de boleta/factura)
├── TiendaBolsas.Data    → EF Core (AppDbContext), datos iniciales y servicios
│                           (ventas, caja, inventario, compras, clientes, reportes, PDF, backup)
├── TiendaBolsas.Sunat   → IFacturadorElectronico: Nubefact, modo de prueba y "sin proveedor" + FacturadorFactory
├── TiendaBolsas.App     → WPF: Vistas, ViewModels, diálogos, tema y servicios de UI
└── TiendaBolsas.Tests   → Pruebas unitarias y de integración
```

**Principios SOLID aplicados:** cada servicio tiene una sola responsabilidad (SRP). La facturación funciona con *Strategy + Factory*, así que para cambiar de proveedor solo se agrega una clase nueva (OCP y DIP). Los ViewModels dependen de interfaces y se inyectan con `Microsoft.Extensions.DependencyInjection`.

## Módulos

- **Punto de venta (F2):** se busca por nombre, medida, color o código de barras. Hay un botón por presentación (unidad, ciento, millar…) y el precio por mayor se aplica solo. El vendedor puede negociar el precio y elegir nota de venta, boleta o factura. El cliente se busca por DNI/RUC. Al cobrar se acepta efectivo con vuelto, Yape, Plin, tarjeta o crédito, y pagos mixtos.
- **Catálogo con imágenes (F3):** tarjetas con foto, precios por menor y por mayor, y stock. Desde aquí se crean o editan productos con su foto y se genera un **catálogo en PDF** con fotos para enviar por WhatsApp.
- **Inventario:** el stock se lleva en unidades base. Incluye kardex por producto, ajustes y mermas, alertas de stock mínimo y valorizado.
- **Compras:** registra el ingreso de mercadería por presentación y recalcula el costo promedio ponderado.
- **Clientes y créditos (F4):** registro con validación de DNI/RUC (dígito verificador), límite de crédito, estado de cuenta y abonos.
- **Caja:** apertura, ingresos y gastos, efectivo esperado contra contado, y cierre con sobrante o faltante.
- **Comprobantes:** estados SUNAT (pendiente, aceptado, rechazado o anulado), insignia **PRUEBA** para los emitidos en modo de prueba, reenvío, reimpresión y anulación con devolución de stock.
- **Reportes:** ventas por día, productos más vendidos, medios de pago, ganancia y margen. Se exportan a Excel.
- **Usuarios y roles:** el Administrador tiene acceso a todo. El Vendedor no ve compras, reportes, usuarios ni configuración.
- **Configuración:** datos de la empresa, régimen tributario (en Nuevo RUS solo se emiten boletas), series, OSE/PSE, impresora y respaldos.
- **Seguridad del inicio de sesión:**
  - Las contraseñas se guardan cifradas con PBKDF2 y nunca en texto plano.
  - Tras 5 intentos fallidos el usuario se bloquea 1 minuto. El bloqueo se guarda en la base, así que reiniciar el programa no lo evita.
  - Hay un botón para mostrar u ocultar la contraseña, y la pantalla no muestra credenciales.
  - Si alguien entra con una contraseña temporal o de fábrica, el sistema obliga a cambiarla.
- **Recuperar contraseñas:**
  - Al crear el administrador se muestra **una sola vez** una *clave de recuperación* (`XXXX-XXXX-XXXX-XXXX`) para copiar, guardar o imprimir.
  - Si el administrador olvida su contraseña: en el ingreso, **¿Olvidaste tu contraseña?** → usuario + clave de recuperación → nueva contraseña. La clave usada deja de servir y se muestra una nueva.
  - Si un vendedor la olvida: el administrador entra a **Usuarios → Restablecer contraseña** y le entrega una contraseña temporal; al ingresar, el vendedor crea la suya.
  - En **Configuración → Seguridad de tu cuenta** el administrador puede generar una clave nueva (confirma su contraseña).
  - No hay correo ni internet de por medio: todo funciona sin conexión. Conviene tener dos administradores.
- **Logo de la empresa:** se sube en *Configuración* y aparece en el inicio de sesión, el menú, el ticket y el catálogo PDF.
- **Respaldo automático diario** de la base de datos, conservando los 15 más recientes.

## Instalación en la PC del cliente

1. Copia `TiendaBolsas-Instalador-1.3.0.exe` a la PC (USB, WhatsApp o Drive).
2. Ábrelo. Como el instalador no tiene firma digital, Windows puede mostrar *"Windows protegió su PC"*: pulsa **Más información → Ejecutar de todas formas**.
3. Sigue el asistente. No pide permisos de administrador ni necesita internet ni .NET instalado. Se crea el acceso **Tienda de Bolsas** en el menú Inicio (y en el escritorio si se marca).
4. **Primer uso:** crea la cuenta del administrador y **guarda la clave de recuperación** que aparece. El sistema abre *Configuración* para completar RUC, razón social, dirección, logo, impresora y ancho del ticket (80 o 58 mm).
5. Registra tus productos en **Catálogo** y abre la caja para empezar a vender.

Los datos quedan en `%LOCALAPPDATA%\TiendaBolsas\` (`tienda.db`, `imagenes\`, `backups\`, `errores.log`). Al desinstalar, los datos **no se borran**; al reinstalar o actualizar se conservan.

**Respaldo y restauración:** *Configuración → Respaldar ahora* guarda una copia; *Restaurar respaldo* reemplaza la base actual (antes guarda una copia de seguridad) y reinicia el sistema. Conviene copiar la carpeta `backups` a un USB o a la nube cada semana.

## Generar el instalador

Requisitos: SDK de .NET 10 e [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```
powershell -ExecutionPolicy Bypass -File instalador\generar-instalador.ps1
```
El script ejecuta las pruebas, publica un único `TiendaBolsas.exe` autocontenido (win-x64) en `publicar\` y compila el instalador en `instalador\Salida\`. Para una nueva versión cambia `Version` en `Directory.Build.props` y `#define Version` en `instalador\TiendaBolsas.iss`.

## Cómo ejecutar (desarrollo)

1. Abre `TiendaBolsas.slnx` en **Visual Studio 2022 (17.13 o superior)** o en Visual Studio 2026, con la carga de trabajo *Desarrollo de escritorio de .NET*.
2. Define **TiendaBolsas.App** como proyecto de inicio y presiona **F5**.
3. **Primer uso:** el sistema no trae usuarios ni contraseñas por defecto. Te pide crear la cuenta del administrador (contraseña de mínimo 8 caracteres, con letras y números). Después creas a los vendedores en *Usuarios*.

La primera vez se crea la base de datos solo con las categorías básicas (sin productos de ejemplo). El esquema se actualiza con migraciones de EF Core al abrir una versión nueva.

Para ejecutar las pruebas: `dotnet test` en la carpeta de la solución.

### Modo demostración y capturas (solo Debug)

```
TiendaBolsas.exe --datos-demo --capturas C:\ruta\capturas
```
Usa una base de datos temporal, con los usuarios de demostración `admin` y `vendedor`, y genera ventas e imágenes de ejemplo. Guarda una captura PNG de cada pantalla y el catálogo en PDF, lo que sirve para el informe o la exposición.

### Prueba completa automática (solo Debug)

```
TiendaBolsas.exe --datos-demo --prueba-completa C:\ruta\resultado
```
Usa el sistema como lo haría el dueño, con los mismos botones y pantallas: abre la caja, crea un producto con foto, lo vende por mayor con boleta y Yape, vende al crédito a un cliente nuevo y recibe su abono. Luego registra una compra, una merma y una anulación, cierra la caja y genera los reportes. Al final escribe `resultado.txt` con cada paso marcado OK o FALLO, junto con capturas de las pantallas.

`--datos-demo --entrar` abre el sistema directamente como administrador con datos de ejemplo, lo que sirve para la exposición.

## Cómo agregar un producto al catálogo

1. Ve a **Catálogo** y pulsa **Nuevo producto**. El código se sugiere solo (P0013, P0014…).
2. Escribe el nombre y elige la categoría. La medida, el color y el material son opcionales.
3. Pulsa **Elegir foto** y busca una imagen JPG o PNG en tu PC. El sistema la endereza, la centra en un cuadrado con fondo blanco y la reduce a 800×800, así todos los productos se ven del mismo tamaño en el catálogo, el punto de venta y el PDF.
4. En **Presentaciones y precios** pon cómo lo vendes. Por ejemplo, *Unidad* trae 1 bolsa a S/ 1.50 y desde 12 se cobra S/ 1.20. *Docena* trae 12 a S/ 15.00. Con **Agregar** sumas filas y con el tacho las quitas.
5. Pon el **stock inicial** en bolsas sueltas, el stock mínimo para la alerta y el costo por unidad. **Sugerir precios** calcula los precios a partir del costo.
6. Pulsa **Guardar producto**. Si falta algo, el sistema lo dice en rojo abajo.

Al guardar, la foto se copia a `%LOCALAPPDATA%\TiendaBolsas\imagenes` (puedes borrar la original). El producto aparece de inmediato en el catálogo, en el punto de venta con un botón por presentación y en el **Catálogo PDF**.

## Boletas electrónicas (SUNAT)

La facturación tiene tres modos, y en la cabecera una insignia muestra siempre cuál está activo:

| Modo | Qué se puede emitir | Cuándo |
|---|---|---|
| **Solo notas de venta** (gris) | Notas de venta internas | Instalación nueva, mientras no hay proveedor contratado |
| **Modo de prueba** (ámbar) | Boletas y facturas marcadas *BOLETA DE PRUEBA · SIN VALOR TRIBUTARIO*, que no se envían a SUNAT | Para practicar o presentar el sistema |
| **Emisión real** (verde) | Boletas y facturas enviadas a SUNAT por Nubefact | En producción |

Para pasar a emisión real:

1. La tienda necesita **RUC activo, Clave SOL y domicilio habido**, y debe ser emisor electrónico.
2. Contrata un **OSE/PSE**, por ejemplo Nubefact. Te dará una **RUTA** y un **TOKEN**.
3. En *Configuración → Facturación electrónica* pega la ruta y el token y pulsa **Activar emisión real**. Los comprobantes de prueba quedan apartados (su serie pasa a `PB001`, `PF001`) y la numeración real empieza en 1.
4. Las ventas se guardan siempre, aunque no haya internet, y se envían en segundo plano cada 90 segundos. Las que fallan quedan como *pendientes* y se reintentan.

Si el modo real queda sin ruta o sin token, los comprobantes se quedan *pendientes*: nunca se marcan como aceptados sin haber pasado por SUNAT.

Reglas implementadas: una boleta mayor a S/ 700 exige identificar al cliente, una factura exige RUC válido, el Nuevo RUS no puede emitir facturas, los correlativos no tienen huecos y nunca se borra una venta (se anula).

## Atajos de teclado

| Tecla | Acción |
|---|---|
| F1 | Inicio |
| F2 | Punto de venta |
| F3 | Catálogo |
| F4 | Clientes |
| F9 | Cobrar (en el punto de venta) |
| F10 | Confirmar el cobro |
| Esc | Cerrar el diálogo |

## Mejoras futuras

- Consulta automática de DNI/RUC por API (RENIEC/SUNAT).
- Firma digital del instalador para evitar el aviso de SmartScreen.
- Envío del comprobante por WhatsApp o correo al cliente.
- Sincronización con la nube para varias cajas.
