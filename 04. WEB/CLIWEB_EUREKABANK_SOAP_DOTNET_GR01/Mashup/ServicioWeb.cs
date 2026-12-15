using System.Configuration;

namespace EurekaBank.Mashup
{
    /// <summary>Servicio del mashup para la web SOAP .NET.</summary>
    public static class ServicioWeb
    {
        public static IServicioMashup Crear(int empleadoId)
        {
            return new ServicioMashupSoap(ConfigurationManager.AppSettings["MashupSoapUrl"] ?? "http://localhost:8086/Service1.svc", empleadoId);
        }
    }
}
