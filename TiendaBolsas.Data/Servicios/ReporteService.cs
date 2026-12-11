using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

public class ReporteService(IDbContextFactory<AppDbContext> factory) : IReporteService
{
    public async Task<ResumenDashboard> DashboardAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var hoy = DateTime.Today;
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

        var ventasMes = await db.Ventas.AsNoTracking().Include(v => v.Detalles)
            .Where(v => v.Fecha >= inicioMes && v.Estado == EstadoVenta.Emitida).ToListAsync();
        var ventasHoy = ventasMes.Where(v => v.Fecha >= hoy).ToList();
        var utilidadHoy = ventasHoy.SelectMany(v => v.Detalles).Sum(d => d.Subtotal - d.UnidadesBase * d.CostoUnitarioBase);

        var stockBajo = await db.Productos.CountAsync(p => p.Activo && p.StockUnidades <= p.StockMinimo);
        var deudas = await db.Clientes.Where(c => c.SaldoDeuda > 0).Select(c => c.SaldoDeuda).ToListAsync();
        var pendientes = await db.Comprobantes.CountAsync(c => c.Estado == EstadoComprobante.Pendiente
                                                                || c.Estado == EstadoComprobante.Error
                                                                || c.Estado == EstadoComprobante.Rechazado);

        return new ResumenDashboard(ventasHoy.Sum(v => v.Total), ventasHoy.Count, ventasMes.Sum(v => v.Total),
            stockBajo, deudas.Sum(), pendientes, Math.Round(utilidadHoy, 2));
    }

    public async Task<List<Venta>> UltimasVentasAsync(int cantidad = 8)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Ventas.AsNoTracking().Include(v => v.Cliente).Include(v => v.Comprobante)
            .OrderByDescending(v => v.Fecha).Take(cantidad).ToListAsync();
    }

    public async Task<ReporteVentas> VentasAsync(DateTime desde, DateTime hasta)
    {
        await using var db = await factory.CreateDbContextAsync();
        var fin = hasta.Date.AddDays(1);
        var ventas = await db.Ventas.AsNoTracking().Include(v => v.Detalles).Include(v => v.Pagos)
            .Where(v => v.Fecha >= desde.Date && v.Fecha < fin && v.Estado == EstadoVenta.Emitida)
            .AsSplitQuery().ToListAsync();
        var nombres = await db.Productos.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Nombre);

        var detalles = ventas.SelectMany(v => v.Detalles).ToList();
        var total = ventas.Sum(v => v.Total);
        var costo = Math.Round(detalles.Sum(d => d.UnidadesBase * d.CostoUnitarioBase), 2);

        var porDia = ventas.GroupBy(v => v.Fecha.Date).OrderBy(g => g.Key)
            .Select(g => new VentaDiaria(g.Key, g.Count(), g.Sum(v => v.Total))).ToList();
        var top = detalles.GroupBy(d => d.ProductoId)
            .Select(g => new ProductoTop(nombres.GetValueOrDefault(g.Key, "?"), g.Sum(d => d.UnidadesBase), g.Sum(d => d.Subtotal)))
            .OrderByDescending(t => t.Total).Take(10).ToList();
        var porMedio = ventas.SelectMany(v => v.Pagos).GroupBy(p => p.Medio)
            .Select(g => new VentaPorMedio(g.Key, g.Sum(p => p.Monto))).OrderByDescending(x => x.Total).ToList();

        return new ReporteVentas(desde.Date, hasta.Date, total, costo, total - costo, ventas.Count,
            ventas.Count == 0 ? 0 : Math.Round(total / ventas.Count, 2), porDia, top, porMedio);
    }

    public async Task<string> ExportarExcelAsync(DateTime desde, DateTime hasta, string rutaArchivo)
    {
        var reporte = await VentasAsync(desde, hasta);
        await using var db = await factory.CreateDbContextAsync();
        var fin = hasta.Date.AddDays(1);
        var ventas = await db.Ventas.AsNoTracking().Include(v => v.Cliente).Include(v => v.Usuario).Include(v => v.Comprobante)
            .Where(v => v.Fecha >= desde.Date && v.Fecha < fin).OrderBy(v => v.Fecha).ToListAsync();
        var productos = await db.Productos.AsNoTracking().Include(p => p.Categoria).Where(p => p.Activo).OrderBy(p => p.Nombre).ToListAsync();

        using var wb = new XLWorkbook();

        var r = wb.Worksheets.Add("Resumen");
        r.Cell(1, 1).Value = $"Reporte de ventas del {desde:dd/MM/yyyy} al {hasta:dd/MM/yyyy}";
        r.Cell(1, 1).Style.Font.Bold = true;
        r.Cell(1, 1).Style.Font.FontSize = 14;
        var filas = new (string, decimal)[]
        {
            ("Ventas", (decimal)reporte.CantidadVentas), ("Total vendido (S/)", reporte.Total), ("Costo (S/)", reporte.Costo),
            ("Utilidad (S/)", reporte.Utilidad), ("Ticket promedio (S/)", reporte.TicketPromedio)
        };
        for (var i = 0; i < filas.Length; i++)
        {
            r.Cell(3 + i, 1).Value = filas[i].Item1;
            r.Cell(3 + i, 2).Value = filas[i].Item2;
        }
        r.Cell(10, 1).Value = "Medio de pago"; r.Cell(10, 2).Value = "Total (S/)";
        var fila = 11;
        foreach (var m in reporte.PorMedio) { r.Cell(fila, 1).Value = m.Medio.ToString(); r.Cell(fila++, 2).Value = m.Total; }
        r.Range(10, 1, 10, 2).Style.Font.Bold = true;
        r.Columns().AdjustToContents();

        var v = wb.Worksheets.Add("Ventas");
        string[] cab = ["Fecha", "Comprobante", "Tipo", "Cliente", "Documento", "Vendedor", "Gravada", "IGV", "Total", "Estado", "SUNAT"];
        for (var i = 0; i < cab.Length; i++) v.Cell(1, i + 1).Value = cab[i];
        fila = 2;
        foreach (var x in ventas)
        {
            v.Cell(fila, 1).Value = x.Fecha;
            v.Cell(fila, 2).Value = x.NumeroCompleto;
            v.Cell(fila, 3).Value = x.TipoComprobante.ToString();
            v.Cell(fila, 4).Value = x.Cliente?.Nombre;
            v.Cell(fila, 5).Value = x.Cliente?.NumeroDocumento;
            v.Cell(fila, 6).Value = x.Usuario?.Nombre;
            v.Cell(fila, 7).Value = x.OpGravada;
            v.Cell(fila, 8).Value = x.Igv;
            v.Cell(fila, 9).Value = x.Total;
            v.Cell(fila, 10).Value = x.Estado.ToString();
            v.Cell(fila, 11).Value = x.Comprobante?.Estado.ToString() ?? "-";
            fila++;
        }
        DarFormatoTabla(v, cab.Length, fila - 1);
        v.Column(1).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

        var t = wb.Worksheets.Add("Top productos");
        t.Cell(1, 1).Value = "Producto"; t.Cell(1, 2).Value = "Unidades"; t.Cell(1, 3).Value = "Total (S/)";
        fila = 2;
        foreach (var p in reporte.TopProductos)
        {
            t.Cell(fila, 1).Value = p.Producto; t.Cell(fila, 2).Value = p.Unidades; t.Cell(fila, 3).Value = p.Total; fila++;
        }
        DarFormatoTabla(t, 3, fila - 1);

        var s = wb.Worksheets.Add("Stock");
        string[] cabS = ["Código", "Producto", "Categoría", "Stock (und)", "Mínimo", "Costo unit.", "Valorizado (S/)"];
        for (var i = 0; i < cabS.Length; i++) s.Cell(1, i + 1).Value = cabS[i];
        fila = 2;
        foreach (var p in productos)
        {
            s.Cell(fila, 1).Value = p.Codigo; s.Cell(fila, 2).Value = p.Nombre; s.Cell(fila, 3).Value = p.Categoria?.Nombre;
            s.Cell(fila, 4).Value = p.StockUnidades; s.Cell(fila, 5).Value = p.StockMinimo;
            s.Cell(fila, 6).Value = p.CostoUnitario; s.Cell(fila, 7).Value = Math.Round(p.StockUnidades * p.CostoUnitario, 2);
            fila++;
        }
        DarFormatoTabla(s, cabS.Length, fila - 1);

        wb.SaveAs(rutaArchivo);
        return rutaArchivo;
    }

    private static void DarFormatoTabla(IXLWorksheet ws, int columnas, int ultimaFila)
    {
        var cab = ws.Range(1, 1, 1, columnas);
        cab.Style.Font.Bold = true;
        cab.Style.Font.FontColor = XLColor.White;
        cab.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
        if (ultimaFila >= 2) ws.Range(1, 1, ultimaFila, columnas).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }
}
