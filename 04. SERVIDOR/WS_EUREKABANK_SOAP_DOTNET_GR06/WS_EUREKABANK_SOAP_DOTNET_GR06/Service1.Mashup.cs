using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace WS_EUREKABANK_SOAP_DOTNET_GR06
{
    // Operaciones del mashup. Las reglas del pago (bloqueos, idempotencia, saldo) viven en los procedimientos
    // de BD_SQLSERVER_Mashup.sql para que esta version y la REST .NET se comporten igual.
    public partial class Service1
    {
        private List<T> Consultar<T>(string sp, Func<SqlDataReader, T> mapear, params (string, object)[] parametros)
        {
            var lista = new List<T>();
            using (var cn = new SqlConnection(ConnStr))
            using (var cmd = new SqlCommand(sp, cn) { CommandType = CommandType.StoredProcedure })
            {
                foreach (var (nombre, valor) in parametros) cmd.Parameters.AddWithValue(nombre, valor ?? DBNull.Value);
                cn.Open();
                using (var rd = cmd.ExecuteReader())
                    while (rd.Read()) lista.Add(mapear(rd));
            }
            return lista;
        }

        private static ComercioInfo AComercio(SqlDataReader rd) => new ComercioInfo
        {
            Exito = true, Mensaje = "",
            Id = (int)rd["IdEstablecimiento"], Nombre = rd["Nombre"].ToString(), Ruc = rd["Ruc"].ToString(),
            CuentaReceptora = rd["NumeroCuenta"].ToString(), ContenidoQr = rd["ContenidoQr"].ToString()
        };

        public List<AgenciaInfo> ListarAgencias() => Consultar("sp_ListarAgencias", rd => new AgenciaInfo
        {
            Codigo = rd["Codigo"].ToString(), Nombre = rd["Nombre"].ToString(), Direccion = rd["Direccion"].ToString(),
            Ciudad = rd["Ciudad"].ToString(), Telefono = rd["Telefono"].ToString(), Horario = rd["Horario"].ToString(),
            Servicios = rd["Servicios"].ToString(),
            Latitud = (double)(decimal)rd["Latitud"], Longitud = (double)(decimal)rd["Longitud"]
        });

        public ComercioInfo ConsultarQR(string contenido)
        {
            try
            {
                var r = Consultar("sp_ConsultarQR", AComercio, ("@Contenido", contenido));
                return r.Count > 0 ? r[0] : new ComercioInfo { Exito = false, Mensaje = "Código QR no válido o inactivo" };
            }
            catch (Exception ex) { Log("CONSULTAR_QR_EXCEPTION | " + ex.Message); return new ComercioInfo { Exito = false, Mensaje = "Error al consultar el QR" }; }
        }

        public ResultadoPagoInfo PagarQR(string numeroCuenta, string contenido, decimal importe, string claveIdempotencia, int empleadoId)
        {
            try
            {
                var r = Consultar("sp_PagarQR", rd => new ResultadoPagoInfo
                {
                    Exito = Convert.ToInt32(rd["Resultado"]) == 1, Mensaje = rd["Mensaje"].ToString(),
                    Referencia = rd["Referencia"].ToString(), Saldo = rd["SaldoNuevo"] is DBNull ? 0 : (decimal)rd["SaldoNuevo"]
                }, ("@NumeroCuenta", numeroCuenta), ("@Contenido", contenido), ("@Importe", importe),
                   ("@Clave", claveIdempotencia), ("@EmpleadoID", empleadoId));
                Log($"PAGO_QR | cuenta={numeroCuenta} | importe={importe} | exito={r[0].Exito} | {r[0].Mensaje}");
                return r[0];
            }
            catch (Exception ex) { Log("PAGO_QR_EXCEPTION | " + ex.Message); return new ResultadoPagoInfo { Exito = false, Mensaje = "Error al procesar el pago" }; }
        }

        public List<PagoInfo> HistorialPagos(string numeroCuenta) => Consultar("sp_HistorialPagos", rd => new PagoInfo
        {
            Referencia = rd["Referencia"].ToString(), Fecha = (DateTime)rd["Fecha"], CuentaOrigen = rd["CuentaOrigen"].ToString(),
            Comercio = rd["Comercio"].ToString(), Importe = (decimal)rd["Importe"], Estado = rd["Estado"].ToString()
        }, ("@NumeroCuenta", numeroCuenta));

        public ResultadoPagoInfo ReversarPago(string referencia, string username, string password)
        {
            try
            {
                var r = Consultar("sp_ReversarPago", rd => new ResultadoPagoInfo
                {
                    Exito = Convert.ToInt32(rd["Resultado"]) == 1, Mensaje = rd["Mensaje"].ToString(), Referencia = referencia
                }, ("@Referencia", referencia), ("@Username", username ?? ""), ("@Password", password ?? ""));
                Log($"REVERSO_QR | ref={referencia} | user={username} | exito={r[0].Exito}");
                return r[0];
            }
            catch (Exception ex) { Log("REVERSO_QR_EXCEPTION | " + ex.Message); return new ResultadoPagoInfo { Exito = false, Mensaje = "Error al reversar el pago" }; }
        }

        public List<ComercioInfo> ListarComercios() => Consultar("sp_ListarComercios", AComercio);

        public ComercioInfo RegistrarComercio(string nombre, string ruc, string numeroCuenta)
        {
            try
            {
                var r = Consultar("sp_RegistrarComercio", rd => new ComercioInfo
                {
                    Exito = Convert.ToInt32(rd["Resultado"]) == 1, Mensaje = rd["Mensaje"].ToString(),
                    Nombre = nombre, Ruc = ruc, CuentaReceptora = numeroCuenta, ContenidoQr = rd["ContenidoQr"].ToString()
                }, ("@Nombre", nombre), ("@Ruc", ruc), ("@NumeroCuenta", numeroCuenta));
                return r[0];
            }
            catch (Exception ex) { Log("REGISTRAR_COMERCIO_EXCEPTION | " + ex.Message); return new ComercioInfo { Exito = false, Mensaje = "Error al registrar el comercio" }; }
        }
    }
}
