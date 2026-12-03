using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Notifications;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Proveedores;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.Linq;

namespace AuxiliarContable.Permisos;

/// <summary>
/// Deja en la campana de cada persona del negocio los avisos del calendario de permisos (<see cref="CalendarioDePermisos.Avisos"/>):
/// 60 y 30 días antes de un vencimiento, lo vencido, el plazo de una multa, los refrendos de enero y el alcohol sin licencia.
/// El freno es el propio aviso: el mismo título no se repite en <see cref="DiasEntreAvisos"/> días. Decisión del dueño (3-dic-2026):
/// solo campana y asistente, sin correo ni Telegram.
/// </summary>
public class AvisosDePermisos : ITransientDependency
{
    public const int DiasEntreAvisos = 40;

    private readonly IRepository<ExpedienteDePermisos, Guid> _expedientes;
    private readonly IRepository<Organizacion, Guid> _organizaciones;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly INotificacionRepository _avisos;
    private readonly IIdentityUserRepository _usuarios;
    private readonly IGuidGenerator _guids;
    private readonly IAsyncQueryableExecuter _consultas;

    public AvisosDePermisos(IRepository<ExpedienteDePermisos, Guid> expedientes, IRepository<Organizacion, Guid> organizaciones,
        IRepository<PerfilFiscal, Guid> perfiles, IRepository<RenglonDeCfdi, Guid> renglones, INotificacionRepository avisos,
        IIdentityUserRepository usuarios, IGuidGenerator guids, IAsyncQueryableExecuter consultas)
    {
        _expedientes = expedientes;
        _organizaciones = organizaciones;
        _perfiles = perfiles;
        _renglones = renglones;
        _avisos = avisos;
        _usuarios = usuarios;
        _guids = guids;
        _consultas = consultas;
    }

    /// <summary>Cuántos avisos dejó.</summary>
    public async Task<int> PrepararAsync(DateTime ahoraUtc)
    {
        var hoy = DateOnly.FromDateTime(ahoraUtc.AddHours(-6)); // hora del centro de México
        var expedientes = await _expedientes.GetListAsync();
        if (expedientes.Count == 0)
        {
            return 0;
        }

        var ids = expedientes.Select(e => e.OrganizacionId).ToList();
        var organizaciones = await _consultas.ToListAsync((await _organizaciones.WithDetailsAsync(o => o.Miembros)).Where(o => ids.Contains(o.Id)));
        var dejados = 0;
        foreach (var fila in expedientes)
        {
            var org = organizaciones.FirstOrDefault(o => o.Id == fila.OrganizacionId);
            if (org is null)
            {
                continue;
            }

            var exp = CalendarioDePermisos.Leer(fila.Datos);
            var licencia = exp.Registros.Any(r => r.Clave == "M-ALC" && CalendarioDePermisos.Estado(r, hoy) != CalendarioDePermisos.Vencido);
            var compra = !licencia && await CompraAlcoholAsync(org.Id, hoy);
            var avisos = CalendarioDePermisos.Avisos(exp, org.Nombre, hoy, compra, licencia);
            if (avisos.Count == 0)
            {
                continue;
            }

            var desde = ahoraUtc.AddDays(-DiasEntreAvisos);
            var url = $"/mi-negocio?cliente={org.Id}&vista=permisos";
            foreach (var miembro in org.Miembros.Where(m => m.Rol >= RolEnOrganizacion.Miembro))
            {
                var usuario = await _usuarios.FindAsync(miembro.UserId);
                if (usuario is null || !usuario.IsActive)
                {
                    continue;
                }

                foreach (var a in avisos)
                {
                    if (await _avisos.ExistsRecentAsync(a.Titulo, usuario.Id, desde))
                    {
                        continue;
                    }

                    await _avisos.InsertAsync(new Notificacion(_guids.Create(), usuario.TenantId, usuario.Id, requiredPermission: null,
                        NotificationSeverity.Warning, a.Titulo, a.Mensaje, url, ahoraUtc));
                    dejados++;
                }
            }
        }

        return dejados;
    }

    private async Task<bool> CompraAlcoholAsync(Guid organizacionId, DateOnly hoy)
    {
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        var rfc = perfil?.Dato(CamposDelPerfil.Rfc)?.Valor?.Trim().ToUpperInvariant() ?? "";
        if (rfc.Length == 0)
        {
            return false;
        }

        var desde = hoy.AddYears(-1);
        return await _consultas.AnyAsync((await _renglones.GetQueryableAsync())
            .Where(r => r.OrganizacionId == organizacionId && r.ReceptorRfc == rfc && r.Fecha >= desde && r.ClaveProdServ.StartsWith(PermisosAppService.ClaveDeAlcohol)));
    }
}
