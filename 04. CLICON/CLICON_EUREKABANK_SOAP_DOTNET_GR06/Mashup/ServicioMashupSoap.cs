using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace EurekaBank.Mashup
{
    /// <summary>
    /// IServicioMashup sobre el servicio WCF (Service1.svc). Arma el sobre SOAP a mano para que el mismo archivo
    /// compile en .NET Framework 4.8 y en MAUI, sin referencias de servicio generadas.
    /// </summary>
    public sealed class ServicioMashupSoap : IServicioMashup
    {
        static readonly XNamespace Tem = "http://tempuri.org/";
        readonly string _url;
        readonly int _empleadoId;

        /// <param name="url">http://host:8086/Service1.svc</param>
        public ServicioMashupSoap(string url, int empleadoId) { _url = url; _empleadoId = empleadoId; }

        public string Nodo { get { return "SOAP · .NET"; } }

        XElement Llamar(string operacion, params (string, object)[] parametros)
        {
            var cuerpo = new StringBuilder();
            foreach (var (nombre, valor) in parametros)
                cuerpo.Append('<').Append(nombre).Append('>').Append(SecurityElement.Escape(Convert.ToString(valor, CultureInfo.InvariantCulture))).Append("</").Append(nombre).Append('>');
            string sobre = "<s:Envelope xmlns:s='http://schemas.xmlsoap.org/soap/envelope/'><s:Body><" + operacion + " xmlns='http://tempuri.org/'>"
                           + cuerpo + "</" + operacion + "></s:Body></s:Envelope>";
#pragma warning disable SYSLIB0014
            var pedido = (HttpWebRequest)WebRequest.Create(_url);
#pragma warning restore SYSLIB0014
            pedido.Method = "POST";
            pedido.ContentType = "text/xml; charset=utf-8";
            pedido.Headers["SOAPAction"] = "\"http://tempuri.org/IService1/" + operacion + "\"";
            pedido.Timeout = 15000;
            var datos = Encoding.UTF8.GetBytes(sobre);
            using (var s = pedido.GetRequestStream()) s.Write(datos, 0, datos.Length);
            using (var resp = (HttpWebResponse)pedido.GetResponse())
            using (var lector = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                var doc = XDocument.Parse(lector.ReadToEnd());
                var resultado = doc.Descendants(Tem + (operacion + "Result")).FirstOrDefault();
                if (resultado == null) throw new IOException("Respuesta SOAP inesperada de " + operacion);
                return resultado;
            }
        }

        static string V(XElement e, string nombre)
        {
            var h = e.Elements().FirstOrDefault(x => x.Name.LocalName == nombre);
            return h == null ? "" : h.Value;
        }
        static decimal D(XElement e, string n) { decimal d; return decimal.TryParse(V(e, n), NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? d : 0; }
        static bool B(XElement e, string n) { return V(e, n) == "true"; }

        static Comercio AComercio(XElement e)
        {
            return new Comercio { Exito = B(e, "Exito"), Mensaje = V(e, "Mensaje"), Nombre = V(e, "Nombre"), Ruc = V(e, "Ruc"), Cuenta = V(e, "CuentaReceptora"), ContenidoQr = V(e, "ContenidoQr") };
        }
        static Resultado AResultado(XElement e)
        {
            return new Resultado { Exito = B(e, "Exito"), Mensaje = V(e, "Mensaje"), Referencia = V(e, "Referencia"), Saldo = D(e, "Saldo") };
        }

        public List<Agencia> Agencias()
        {
            return Llamar("ListarAgencias").Elements().Select(e => new Agencia
            {
                Codigo = V(e, "Codigo"), Nombre = V(e, "Nombre"), Direccion = V(e, "Direccion"), Ciudad = V(e, "Ciudad"), Telefono = V(e, "Telefono"),
                Horario = V(e, "Horario"), Servicios = V(e, "Servicios"), Latitud = (double)D(e, "Latitud"), Longitud = (double)D(e, "Longitud")
            }).ToList();
        }

        public Comercio ConsultarQR(string contenido) { return AComercio(Llamar("ConsultarQR", ("contenido", contenido))); }

        public Resultado Pagar(string cuenta, string contenido, decimal importe, string clave)
        {
            return AResultado(Llamar("PagarQR", ("numeroCuenta", cuenta), ("contenido", contenido), ("importe", importe), ("claveIdempotencia", clave), ("empleadoId", _empleadoId)));
        }

        public List<Pago> Historial(string cuenta)
        {
            return Llamar("HistorialPagos", ("numeroCuenta", cuenta)).Elements().Select(e => new Pago
            {
                Referencia = V(e, "Referencia"), Fecha = V(e, "Fecha"), CuentaOrigen = V(e, "CuentaOrigen"), Comercio = V(e, "Comercio"), Estado = V(e, "Estado"), Importe = D(e, "Importe")
            }).ToList();
        }

        public Resultado Reversar(string referencia, string usuario, string clave)
        {
            return AResultado(Llamar("ReversarPago", ("referencia", referencia), ("username", usuario), ("password", clave)));
        }

        public List<Comercio> Comercios() { return Llamar("ListarComercios").Elements().Select(AComercio).ToList(); }

        public Comercio RegistrarComercio(string nombre, string ruc, string cuenta)
        {
            return AComercio(Llamar("RegistrarComercio", ("nombre", nombre), ("ruc", ruc), ("numeroCuenta", cuenta)));
        }

        public decimal Saldo(string cuenta)
        {
            var c = Llamar("ObtenerTodasCuentasEstado").Elements().FirstOrDefault(e => V(e, "NumeroCuenta") == cuenta);
            if (c == null) throw new InvalidOperationException("La cuenta no existe.");
            return D(c, "Saldo");
        }
    }
}
