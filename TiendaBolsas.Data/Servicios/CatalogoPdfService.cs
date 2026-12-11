using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

/// <summary>Genera un catálogo en PDF con fotos y precios para enviar por WhatsApp o imprimir.</summary>
public class CatalogoPdfService(IDbContextFactory<AppDbContext> factory, IRutasApp rutas) : ICatalogoPdfService
{
    static CatalogoPdfService() => QuestPDF.Settings.License = LicenseType.Community;

    public async Task<string> GenerarAsync(string rutaArchivo, int? categoriaId = null, bool mostrarPrecios = true)
    {
        await using var db = await factory.CreateDbContextAsync();
        var config = await db.Configuraciones.AsNoTracking().FirstAsync();
        var q = db.Productos.AsNoTracking().Include(p => p.Categoria).Include(p => p.Presentaciones).Where(p => p.Activo);
        if (categoriaId is > 0) q = q.Where(p => p.CategoriaId == categoriaId);
        var productos = await q.ToListAsync();
        var grupos = productos.GroupBy(p => p.Categoria?.Nombre ?? "Otros").OrderBy(g => g.Key).ToList();

        const string acento = "#0F766E";
        Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#1E293B"));

                page.Header().PaddingBottom(12).Row(row =>
                {
                    if (File.Exists(rutas.RutaLogo))
                    {
                        try { row.ConstantItem(60).Height(60).Image(File.ReadAllBytes(rutas.RutaLogo)).FitArea(); row.ConstantItem(12); }
                        catch { /* logo dañado: se omite */ }
                    }
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(string.IsNullOrWhiteSpace(config.NombreComercial) ? config.RazonSocial : config.NombreComercial)
                            .FontSize(22).Bold().FontColor(acento);
                        col.Item().Text("Catálogo de productos").FontSize(12).FontColor("#64748B");
                    });
                    row.ConstantItem(190).AlignRight().Column(col =>
                    {
                        col.Item().AlignRight().Text(config.Direccion).FontSize(9);
                        if (!string.IsNullOrWhiteSpace(config.Telefono)) col.Item().AlignRight().Text($"Pedidos: {config.Telefono}").FontSize(9).Bold();
                        if (!string.IsNullOrWhiteSpace(config.Yape)) col.Item().AlignRight().Text($"Yape: {config.Yape}").FontSize(9);
                        col.Item().AlignRight().Text($"Actualizado: {DateTime.Now:dd/MM/yyyy}").FontSize(8).FontColor("#64748B");
                    });
                });

                page.Content().Column(col =>
                {
                    foreach (var grupo in grupos)
                    {
                        col.Item().PaddingTop(8).PaddingBottom(6).Background(acento).Padding(6)
                            .Text(grupo.Key.ToUpperInvariant()).FontColor(Colors.White).Bold();

                        col.Item().Table(tabla =>
                        {
                            tabla.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                            foreach (var p in grupo.OrderBy(x => x.Nombre))
                            {
                                tabla.Cell().Padding(5).Border(1).BorderColor("#E2E8F0").Column(card =>
                                {
                                    var ruta = string.IsNullOrWhiteSpace(p.Imagen) ? null : Path.Combine(rutas.CarpetaImagenes, p.Imagen);
                                    var foto = card.Item().Height(110).Background("#F1F5F9").AlignCenter().AlignMiddle();
                                    if (ruta is not null && File.Exists(ruta))
                                    {
                                        try { foto.Image(File.ReadAllBytes(ruta)).FitArea(); }
                                        catch { foto.Text("Sin foto").FontColor("#94A3B8"); }
                                    }
                                    else foto.Text("Sin foto").FontColor("#94A3B8");

                                    card.Item().PaddingHorizontal(6).PaddingTop(6).Text(p.Nombre).Bold().FontSize(10);
                                    var detalle = string.Join(" · ", new[] { p.Medida, p.Color, p.Material }.Where(x => !string.IsNullOrWhiteSpace(x)));
                                    if (detalle.Length > 0) card.Item().PaddingHorizontal(6).Text(detalle).FontSize(8).FontColor("#64748B");
                                    card.Item().PaddingHorizontal(6).Text($"Cód. {p.Codigo}").FontSize(7).FontColor("#94A3B8");

                                    if (mostrarPrecios)
                                        foreach (var pr in p.Presentaciones.OrderBy(x => x.Factor))
                                        {
                                            card.Item().PaddingHorizontal(6).PaddingTop(2).Row(r =>
                                            {
                                                r.RelativeItem().Text(pr.ToString()).FontSize(8);
                                                r.AutoItem().Text($"S/ {pr.PrecioMenor:N2}").FontSize(9).Bold().FontColor(acento);
                                            });
                                            if (pr.CantidadMayor > 0 && pr.PrecioMayor > 0)
                                                card.Item().PaddingHorizontal(6).Text($"x mayor (desde {pr.CantidadMayor}): S/ {pr.PrecioMayor:N2}")
                                                    .FontSize(7).FontColor("#B45309");
                                        }
                                    card.Item().Height(6);
                                });
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Precios incluyen IGV · Página ").FontSize(8).FontColor("#64748B");
                    t.CurrentPageNumber().FontSize(8);
                    t.Span(" de ").FontSize(8);
                    t.TotalPages().FontSize(8);
                });
            });
        }).GeneratePdf(rutaArchivo);

        return rutaArchivo;
    }
}
