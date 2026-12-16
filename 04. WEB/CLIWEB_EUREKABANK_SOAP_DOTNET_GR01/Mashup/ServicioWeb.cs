// La dirección es la del endpoint WCF de Web.config, la misma que usa el resto de la web

namespace EurekaBank.Mashup
{
    /// <summary>Servicio del mashup para la web SOAP .NET.</summary>
    public static class ServicioWeb
    {
        public static IServicioMashup Crear(int empleadoId)
        {
            return new ServicioMashupSoap(new EurekaServiceRef.Service1Client().Endpoint.Address.Uri.AbsoluteUri, empleadoId);
        }
    }
}
