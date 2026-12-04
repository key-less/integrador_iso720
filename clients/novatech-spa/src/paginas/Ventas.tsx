import { useState } from 'react';
import { Link } from 'react-router-dom';
import { listarVentas } from '../api/endpoints';
import type { EstadoVenta } from '../api/tipos';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { Cargando, ErrorCarga, Vacio } from '../componentes/Estados';
import { InsigniaVenta } from '../componentes/Insignia';
import { Paginacion } from '../componentes/Paginacion';
import { TEXTO_ESTADO_VENTA, formatoFechaHora, formatoMoneda } from '../formato';
import { useCarga } from '../hooks';

const TAMANO_PAGINA = 20;
const ESTADOS = Object.keys(TEXTO_ESTADO_VENTA) as EstadoVenta[];

/**
 * Ventas del usuario (o todas, con permiso). Quien autoriza abre la pantalla en las pendientes: es su cola de
 * trabajo; el vendedor la abre en todas para seguir el estado de lo que envió.
 */
export function Ventas() {
  const { http, tienePermiso } = useAuth();
  const autoriza = tienePermiso(PERMISOS.ventasAutorizar);
  const [estado, setEstado] = useState<EstadoVenta | ''>(autoriza ? 'Pendiente' : '');
  const [pagina, setPagina] = useState(1);

  const carga = useCarga(
    (signal) => listarVentas(http, { estado: estado || undefined, pagina, tamanoPagina: TAMANO_PAGINA }, signal),
    [http, estado, pagina],
  );
  const datos = carga.datos;

  return (
    <section className="pagina" aria-labelledby="titulo-ventas">
      <header className="pagina__encabezado">
        <div>
          <h1 id="titulo-ventas">{autoriza ? 'Ventas por autorizar' : 'Mis ventas'}</h1>
          <p className="texto-tenue">
            {autoriza
              ? 'Revise cada venta pendiente y autorícela o recházela. No puede autorizar las suyas.'
              : 'Cada venta espera la autorización de un supervisor antes de facturarse.'}
          </p>
        </div>
        {tienePermiso(PERMISOS.ventasCrear) && (
          <Link to="/ventas/nueva" className="boton boton--primario">
            Nueva venta
          </Link>
        )}
      </header>

      <div className="tarjeta">
        <form className="filtros" onSubmit={(e) => e.preventDefault()}>
          <div className="campo">
            <label htmlFor="estado-venta">Estado</label>
            <select
              id="estado-venta"
              value={estado}
              onChange={(e) => {
                setEstado(e.target.value as EstadoVenta | '');
                setPagina(1);
              }}
            >
              <option value="">Todas</option>
              {ESTADOS.map((e) => (
                <option key={e} value={e}>
                  {TEXTO_ESTADO_VENTA[e]}
                </option>
              ))}
            </select>
          </div>
        </form>

        {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}
        {carga.fase === 'cargando' && !datos && <Cargando texto="Cargando ventas…" />}
        {datos && datos.items.length === 0 && carga.fase !== 'cargando' && (
          <Vacio titulo={estado === 'Pendiente' ? 'No hay ventas pendientes de autorización.' : 'No hay ventas que mostrar.'} />
        )}

        {datos && datos.items.length > 0 && (
          <div className="tabla-contenedor" aria-busy={carga.fase === 'cargando'}>
            <table className="tabla">
              <caption className="solo-lectores">Ventas</caption>
              <thead>
                <tr>
                  <th scope="col">Venta</th>
                  <th scope="col">Fecha</th>
                  <th scope="col">Cliente</th>
                  <th scope="col">Vendedor</th>
                  <th scope="col">Estado</th>
                  <th scope="col" className="num">
                    Total
                  </th>
                </tr>
              </thead>
              <tbody>
                {datos.items.map((v) => (
                  <tr key={v.id}>
                    <td>
                      <Link to={`/ventas/${v.id}`}>{v.numeroVenta}</Link>
                    </td>
                    <td>{formatoFechaHora(v.fecha)}</td>
                    <td>{v.cliente}</td>
                    <td>{v.vendedor}</td>
                    <td>
                      <InsigniaVenta estado={v.estado} />
                    </td>
                    <td className="num">{formatoMoneda(v.total)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {datos && (
          <Paginacion
            pagina={datos.pagina}
            totalPaginas={datos.totalPaginas}
            totalRegistros={datos.totalRegistros}
            alCambiar={setPagina}
            deshabilitado={carga.fase === 'cargando'}
          />
        )}
      </div>
    </section>
  );
}
