using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.Servicios;

/// <summary>Construye el ticket de 80 mm (representación impresa) e imprime.</summary>
public class TicketService(IConfiguracionService configuracion)
{
    private double _ancho = 280;
    private double _escala = 1;

    public async Task<FlowDocument> ConstruirAsync(Venta v)
    {
        var c = await configuracion.ObtenerAsync();
        // Área imprimible: ~72 mm en papel de 80 mm y ~48 mm en papel de 58 mm.
        _ancho = c.AnchoTicketMm == 58 ? 185 : 280;
        _escala = c.AnchoTicketMm == 58 ? 0.85 : 1;
        var doc = new FlowDocument
        {
            PageWidth = _ancho + 16, ColumnWidth = _ancho + 16, PagePadding = new Thickness(8),
            FontFamily = new FontFamily("Consolas"), FontSize = 11 * _escala, Background = Brushes.White, Foreground = Brushes.Black, TextAlignment = TextAlignment.Left
        };

        if (Logo.EsPersonalizado)
            doc.Blocks.Add(new BlockUIContainer(new Image { Source = Logo.Obtener(), Width = 90, Height = 90, Stretch = Stretch.Uniform }));
        Parrafo(doc, string.IsNullOrWhiteSpace(c.NombreComercial) ? c.RazonSocial : c.NombreComercial, 14, true, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.NombreComercial)) Parrafo(doc, c.RazonSocial, 10, false, TextAlignment.Center);
        Parrafo(doc, $"RUC {c.Ruc}", 11, true, TextAlignment.Center);
        Parrafo(doc, c.Direccion, 10, false, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.Telefono)) Parrafo(doc, $"Telf: {c.Telefono}", 10, false, TextAlignment.Center);
        Linea(doc);

        // Comprobante de prueba: nunca debe parecer uno real.
        var esPrueba = v.TipoComprobante != TipoComprobante.NotaVenta &&
                       (v.Comprobante?.EsPrueba == true ||
                        (c.ModoFacturacion == ModoFacturacion.Simulado && v.Comprobante?.Estado != EstadoComprobante.Aceptado));
        var titulo = v.TipoComprobante switch
        {
            TipoComprobante.Boleta => esPrueba ? "BOLETA DE PRUEBA" : "BOLETA DE VENTA ELECTRÓNICA",
            TipoComprobante.Factura => esPrueba ? "FACTURA DE PRUEBA" : "FACTURA ELECTRÓNICA",
            _ => "NOTA DE VENTA"
        };
        if (esPrueba) Parrafo(doc, "*** SIN VALOR TRIBUTARIO ***", 12, true, TextAlignment.Center);
        Parrafo(doc, titulo, 12, true, TextAlignment.Center);
        Parrafo(doc, v.NumeroCompleto, 12, true, TextAlignment.Center);
        Linea(doc);
        Parrafo(doc, $"Fecha: {v.Fecha:dd/MM/yyyy HH:mm}", 10);
        if (v.Cliente is { } cli)
        {
            Parrafo(doc, $"Cliente: {cli.Nombre}", 10);
            if (!string.IsNullOrWhiteSpace(cli.NumeroDocumento))
                Parrafo(doc, $"{(cli.TipoDocumento == TipoDocumentoIdentidad.Ruc ? "RUC" : "DNI")}: {cli.NumeroDocumento}", 10);
            if (!string.IsNullOrWhiteSpace(cli.Direccion) && v.TipoComprobante == TipoComprobante.Factura)
                Parrafo(doc, $"Dir.: {cli.Direccion}", 10);
        }
        if (v.Usuario is not null) Parrafo(doc, $"Atendido por: {v.Usuario.Nombre}", 10);
        Linea(doc);

        var tabla = new Table { CellSpacing = 0 };
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.14) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.57) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.29) });
        var grupo = new TableRowGroup();
        grupo.Rows.Add(Fila(true, "CANT", "DESCRIPCIÓN", "IMPORTE"));
        foreach (var d in v.Detalles)
        {
            grupo.Rows.Add(Fila(false, d.Cantidad.ToString("0.##"), d.Descripcion, d.Subtotal.ToString("N2")));
            grupo.Rows.Add(Fila(false, "", $"  P.U. {d.PrecioUnitario:N2}", ""));
        }
        tabla.RowGroups.Add(grupo);
        doc.Blocks.Add(tabla);
        Linea(doc);

        if (v.TipoComprobante != TipoComprobante.NotaVenta)
        {
            if (v.OpGravada > 0) Total(doc, "OP. GRAVADA", v.OpGravada);
            if (v.OpExonerada > 0) Total(doc, "OP. EXONERADA", v.OpExonerada);
            Total(doc, $"IGV ({c.PorcentajeIgv:0}%)", v.Igv);
        }
        Total(doc, "TOTAL S/", v.Total, true);
        Parrafo(doc, ReglasComprobante.NumeroALetras(v.Total), 9);
        Linea(doc);
        foreach (var p in v.Pagos)
            Total(doc, p.Medio == MedioPago.Credito ? "CRÉDITO" : p.Medio.ToString().ToUpper(), p.Medio == MedioPago.Efectivo ? p.Monto + v.Vuelto : p.Monto);
        if (v.Vuelto > 0) Total(doc, "VUELTO", v.Vuelto);

        if (esPrueba)
        {
            Linea(doc);
            Parrafo(doc, "Comprobante generado en MODO PRUEBA. No fue enviado a SUNAT y no sustenta gasto ni crédito fiscal.", 9, true, TextAlignment.Center);
        }
        else if (v.TipoComprobante != TipoComprobante.NotaVenta)
        {
            Linea(doc);
            var qr = v.Comprobante?.CadenaQr ?? ReglasComprobante.CadenaQr(c, v);
            doc.Blocks.Add(new BlockUIContainer(new Image { Source = GenerarQr(qr), Width = 120, Height = 120 }));
            if (!string.IsNullOrWhiteSpace(v.Comprobante?.Hash)) Parrafo(doc, $"Hash: {v.Comprobante.Hash}", 8, false, TextAlignment.Center);
            Parrafo(doc, "Representación impresa del comprobante electrónico. Consulte su validez en www.sunat.gob.pe", 8, false, TextAlignment.Center);
            if (v.Comprobante is { Estado: not EstadoComprobante.Aceptado })
                Parrafo(doc, "(Comprobante en proceso de envío a SUNAT)", 8, false, TextAlignment.Center);
        }
        else
        {
            Parrafo(doc, c.EmiteElectronicos
                ? "Documento interno, no válido como comprobante de pago. Solicite su boleta."
                : "Documento interno, no válido como comprobante de pago.", 8, false, TextAlignment.Center);
        }
        if (v.Estado == EstadoVenta.Anulada) Parrafo(doc, "*** ANULADO ***", 14, true, TextAlignment.Center);
        Linea(doc);
        Parrafo(doc, c.PieTicket, 10, true, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.Yape)) Parrafo(doc, $"Yape / Plin: {c.Yape}", 10, false, TextAlignment.Center);
        return doc;
    }

    public async Task ImprimirAsync(FlowDocument doc, bool preguntarImpresora)
    {
        var c = await configuracion.ObtenerAsync();
        var dlg = new PrintDialog();
        if (!string.IsNullOrWhiteSpace(c.Impresora) && !preguntarImpresora)
        {
            try { dlg.PrintQueue = new PrintQueue(new LocalPrintServer(), c.Impresora); }
            catch { if (dlg.ShowDialog() != true) return; }
        }
        else if (dlg.ShowDialog() != true) return;

        doc.PageHeight = double.NaN;
        var paginador = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        dlg.PrintDocument(paginador, "Ticket de venta");
    }

    public static List<string> Impresoras()
    {
        try { return new LocalPrintServer().GetPrintQueues().Select(q => q.Name).ToList(); }
        catch { return []; }
    }

    public static BitmapImage GenerarQr(string texto)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(texto, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(6);
        var bmp = new BitmapImage();
        using var ms = new MemoryStream(png);
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private void Parrafo(FlowDocument d, string texto, double tam = 11, bool negrita = false, TextAlignment alin = TextAlignment.Left) =>
        d.Blocks.Add(new Paragraph(new Run(texto)) { FontSize = tam * _escala, FontWeight = negrita ? FontWeights.Bold : FontWeights.Normal, TextAlignment = alin, Margin = new Thickness(0, 1, 0, 1) });

    private void Linea(FlowDocument d) =>
        d.Blocks.Add(new Paragraph(new Run(new string('-', _ancho < 200 ? 30 : 40))) { Margin = new Thickness(0), FontSize = 10, TextAlignment = TextAlignment.Center });

    private void Total(FlowDocument d, string etiqueta, decimal monto, bool grande = false)
    {
        var tabla = new Table { CellSpacing = 0, Margin = new Thickness(0) };
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.64) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.36) });
        var g = new TableRowGroup();
        var f = new TableRow();
        var peso = grande ? FontWeights.Bold : FontWeights.Normal;
        f.Cells.Add(new TableCell(new Paragraph(new Run(etiqueta)) { TextAlignment = TextAlignment.Right, FontWeight = peso, FontSize = (grande ? 13 : 11) * _escala }));
        f.Cells.Add(new TableCell(new Paragraph(new Run(monto.ToString("N2"))) { TextAlignment = TextAlignment.Right, FontWeight = peso, FontSize = (grande ? 13 : 11) * _escala }));
        g.Rows.Add(f);
        tabla.RowGroups.Add(g);
        d.Blocks.Add(tabla);
    }

    private static TableRow Fila(bool cabecera, string a, string b, string c)
    {
        var f = new TableRow();
        var peso = cabecera ? FontWeights.Bold : FontWeights.Normal;
        f.Cells.Add(new TableCell(new Paragraph(new Run(a)) { FontWeight = peso, Margin = new Thickness(0) }));
        f.Cells.Add(new TableCell(new Paragraph(new Run(b)) { FontWeight = peso, Margin = new Thickness(0) }));
        f.Cells.Add(new TableCell(new Paragraph(new Run(c)) { FontWeight = peso, TextAlignment = TextAlignment.Right, Margin = new Thickness(0) }));
        return f;
    }
}
