namespace AuxiliarContable.Settings;

public static class AuxiliarContableSettings
{
    private const string Prefix = "AuxiliarContable";

    /// <summary>
    /// Hasta qué versión de <c>PermisosNuevosPorVersion</c> se concedieron ya los permisos a
    /// los roles existentes. Interno: nadie lo edita.
    /// </summary>
    public const string VersionPermisosSembrados = Prefix + ".Permisos.VersionSembrada";

    /// <summary>
    /// El criterio con que el motor arma las pólizas y con el que ya se rehicieron todos los meses. Si el motor cambia de
    /// criterio (p. ej. 2-dic-2026: lo que se debe por gastos e inversiones va a acreedores, no a proveedores), al arrancar
    /// se piden de nuevo todos los meses para que ninguno quede con el criterio viejo.
    /// </summary>
    public const string CriterioDeLasPolizas = Prefix + ".Contabilidad.CriterioDeLasPolizas";

    /// <summary>
    /// El chat con IA (API de Claude). Apagado, la consola se usa solo por pantallas: el menú y la
    /// portada no lo enseñan y el servicio lo rechaza. Se enciende sin desplegar código con
    /// <c>Asistente__Habilitado=true</c> en el env (systemd ignora los nombres con punto; alias en Program.cs) (y la API key de Claude).
    /// </summary>
    public const string AsistenteHabilitado = Prefix + ".Asistente.Habilitado";
}
