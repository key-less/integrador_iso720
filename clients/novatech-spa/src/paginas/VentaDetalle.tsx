import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { autorizarVenta, obtenerVenta, rechazarVenta } from '../api/endpoints';
import { ApiError } from '../api/errores';
import type { VentaApi, VentaRespuesta } from '../api/tipos';
import { useAuth } from '../auth/AuthContext';
import { Aviso, Cargando, DetalleError, ErrorCarga } from '../componentes/Estados';
import { InsigniaVenta } from '../componentes/Insignia';
import { TEXTO_METODO_PAGO, formatoFechaHora, formatoMoneda, texto } from '../formato';
import { useCarga } from '../hooks';
import { useCarrito } from '../ventas/CarritoContext';
import type { EstadoSolicitudEnviada } from './NuevaVenta';

/** Estado navegable que recibe la pantalla de la factura al autorizar una venta. */
export interface EstadoVentaEmitida {
  venta: VentaRespuesta;
}

/** Igual que el servidor (`PoliticaAutorizacion`): el motivo del rechazo queda en la venta y lo lee el vendedor. */
const MOTIVO_MINIMO = 5;
const MOTIVO_MAXIMO = 500;

type Operacion = { fase: 'inactiva' } | { fase: 'enviando' } | { fase: 'error'; error: unknown };

function Revision({ venta }: { venta: VentaApi }) {
  if (venta.estado === 'Pendiente') {
    return (
      <Aviso tipo="info" titulo="Pendiente de autorización.">
        <p>
          {venta.puedeAutorizar
            ? 'Revise los productos y el total. Al autorizar se emite la factura electrónica y se descarga el inventario.'
            : 'Espera la autorización de un supervisor. Nadie autoriza su propia venta.'}
        </p>
      </Aviso>
    );
  }
  if (venta.estado === 'Rechazada') {
    return (
      <Aviso tipo="error" titulo="Venta rechazada.">
        <p>
          Motivo: <strong>{venta.motivoRechazo ?? '—'}</strong>
        </p>
        <p className="texto-tenue">
          Rechazada por {venta.revisadaPor ?? '—'} el {formatoFechaHora(venta.fechaRevision)}. Si corresponde, registre una venta nueva.
        </p>
      </Aviso>
    );
  }
  return (
    <Aviso tipo="exito" titulo={venta.estado === 'Anulada' ? 'Venta facturada y luego anulada.' : 'Venta autorizada y facturada.'}>
      {venta.revisadaPor && (
        <p className="texto-tenue">
          Autorizada por {venta.revisadaPor} el {formatoFechaHora(venta.fechaRevision)}.
        </p>
      )}
      {venta.facturaId !== null && (
        <p>
          <Link to={`/facturas/${venta.facturaId}`}>Ver la factura {venta.numeroFactura}</Link>
        </p>
      )}
    </Aviso>
  );
}

function Decision({ venta, alRechazar }: { venta: VentaApi; alRechazar(): void }) {
  const { http } = useAuth();
  const { registrarFactura } = useCarrito();
  const navegar = useNavigate();
  const [motivo, setMotivo] = useState('');
  const [operacion, setOperacion] = useState<Operacion>({ fase: 'inactiva' });
  const enviandoRef = useRef(false);
  const avisoRef = useRef<HTMLDivElement>(null);
  const motivoValido = motivo.trim().length >= MOTIVO_MINIMO && motivo.trim().length <= MOTIVO_MAXIMO;
  const ocupado = operacion.fase === 'enviando';

  useEffect(() => {
    if (operacion.fase === 'error') avisoRef.current?.focus();
  }, [operacion]);

  async function ejecutar(accion: () => Promise<void>) {
    if (enviandoRef.current) return;
    enviandoRef.current = true;
    setOperacion({ fase: 'enviando' });
    try {
      await accion();
    } catch (error) {
      setOperacion({ fase: 'error', error });
    } finally {
      enviandoRef.current = false;
    }
  }

  const autorizar = () =>
    ejecutar(async () => {
      const factura = await autorizarVenta(http, venta.id, venta.total);
      registrarFactura({
        facturaId: factura.facturaId,
        numeroFactura: factura.numeroFactura,
        encf: factura.encf,
        total: factura.total,
        emitidaEn: new Date().toISOString(),
      });
      const estado: EstadoVentaEmitida = { venta: factura };
      navegar(`/facturas/${factura.facturaId}`, { state: estado });
    });

  const rechazar = () =>
    ejecutar(async () => {
      await rechazarVenta(http, venta.id, motivo.trim());
      setOperacion({ fase: 'inactiva' });
      alRechazar();
    });

  return (
    <div className="revision">
      {operacion.fase === 'error' && (
        <Aviso
          ref={avisoRef}
          tipo="error"
          titulo={operacion.error instanceof ApiError ? operacion.error.explicacion : 'La operación no se completó.'}
        >
          <DetalleError error={operacion.error} />
        </Aviso>
      )}

      {venta.puedeAutorizar && (
        <div className="tarjeta">
          <h2 className="tarjeta__titulo">Autorizar</h2>
          <p className="texto-tenue">
            Se factura por el total de {formatoMoneda(venta.total)}. Si el precio cambió desde que se registró la venta, el servidor lo
            rechaza y hay que revisarla de nuevo.
          </p>
          <button type="button" className="boton boton--primario boton--bloque" onClick={autorizar} disabled={ocupado}>
            {ocupado ? 'Procesando…' : 'Autorizar y emitir factura'}
          </button>
        </div>
      )}

      {venta.puedeRechazar && (
        <form
          className="tarjeta revision__rechazo"
          onSubmit={(e) => {
            e.preventDefault();
            if (motivoValido) void rechazar();
          }}
        >
          <h2 className="tarjeta__titulo">Rechazar</h2>
          <div className="campo">
            <label htmlFor="motivo-rechazo">Motivo del rechazo</label>
            <textarea
              id="motivo-rechazo"
              value={motivo}
              maxLength={MOTIVO_MAXIMO}
              onChange={(e) => setMotivo(e.target.value)}
              aria-describedby="ayuda-motivo"
              disabled={ocupado}
            />
            <p id="ayuda-motivo" className="campo__ayuda">
              Entre {MOTIVO_MINIMO} y {MOTIVO_MAXIMO} caracteres. El vendedor lo verá en la venta; el rechazo es definitivo.
            </p>
          </div>
          <button type="submit" className="boton boton--peligro boton--bloque" disabled={ocupado || !motivoValido}>
            Rechazar venta
          </button>
        </form>
      )}
    </div>
  );
}

export function VentaDetalle() {
  const { id } = useParams();
  const ventaId = Number(id);
  const idValido = Number.isInteger(ventaId) && ventaId > 0;
  const { http } = useAuth();
  const ubicacion = useLocation();
  const enviada = (ubicacion.state as EstadoSolicitudEnviada | null)?.solicitud;
  const avisoRef = useRef<HTMLDivElement>(null);

  const carga = useCarga(
    (signal) => (idValido ? obtenerVenta(http, ventaId, signal) : Promise.reject(new Error('Identificador no válido.'))),
    [http, ventaId, idValido],
  );

  useEffect(() => {
    if (enviada) avisoRef.current?.focus();
  }, [enviada]);

  if (!idValido) {
    return (
      <section className="pagina">
        <Aviso tipo="advertencia" titulo="El identificador de la venta no es válido." />
      </section>
    );
  }

  const v = carga.datos;

  return (
    <section className="pagina" aria-labelledby="titulo-venta-detalle">
      <nav className="migas" aria-label="Ruta de navegación">
        <Link to="/ventas">Ventas</Link> <span aria-hidden="true">/</span> <span>{v?.numeroVenta ?? `Venta ${ventaId}`}</span>
      </nav>

      {enviada && (
        <Aviso
          ref={avisoRef}
          tipo={enviada.esReintento ? 'info' : 'exito'}
          titulo={enviada.esReintento ? 'La venta ya estaba registrada.' : 'Venta enviada a autorización.'}
        >
          <p>
            {enviada.mensaje ||
              (enviada.esReintento
                ? 'El servidor reconoció la operación y devolvió la venta original; no se registró dos veces.'
                : 'Un supervisor debe autorizarla para emitir la factura.')}
          </p>
        </Aviso>
      )}

      {carga.fase === 'cargando' && !v && <Cargando texto="Cargando venta…" />}
      {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}

      {v && (
        <>
          <article className="tarjeta">
            <header className="pagina__encabezado">
              <div>
                <h1 id="titulo-venta-detalle">Venta {v.numeroVenta}</h1>
                <p className="texto-tenue">
                  {formatoFechaHora(v.fecha)} · Vendedor: {v.vendedor}
                </p>
              </div>
              <InsigniaVenta estado={v.estado} />
            </header>

            <dl className="datos datos--compactos">
              <div>
                <dt>Cliente</dt>
                <dd>
                  {v.cliente.nombre} <span className="texto-tenue mono">{v.cliente.documento}</span>
                </dd>
              </div>
              <div>
                <dt>Forma de pago</dt>
                <dd>
                  {texto(TEXTO_METODO_PAGO, v.metodoPago)}
                  {v.metodoPago === 'Credito' && ` · ${v.diasCredito} días`}
                </dd>
              </div>
            </dl>

            <div className="tabla-contenedor">
              <table className="tabla">
                <caption className="solo-lectores">Productos de la venta</caption>
                <thead>
                  <tr>
                    <th scope="col">Producto</th>
                    <th scope="col" className="num">
                      Cantidad
                    </th>
                    <th scope="col" className="num">
                      Precio
                    </th>
                    <th scope="col" className="num">
                      Desc. %
                    </th>
                    <th scope="col" className="num">
                      Importe
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {v.lineas.map((l) => (
                    <tr key={l.productoId}>
                      <td>
                        <span className="fuerte">{l.producto}</span>
                        <span className="texto-tenue mono bloque">{l.sku}</span>
                      </td>
                      <td className="num">{l.cantidad}</td>
                      <td className="num">{formatoMoneda(l.precioUnitario)}</td>
                      <td className="num">{l.descuentoPorcentaje}</td>
                      <td className="num">{formatoMoneda(l.total)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <dl className="totales">
              <div>
                <dt>Subtotal</dt>
                <dd>{formatoMoneda(v.subTotal)}</dd>
              </div>
              <div>
                <dt>Descuentos</dt>
                <dd>−{formatoMoneda(v.descuentoTotal)}</dd>
              </div>
              <div>
                <dt>ITBIS</dt>
                <dd>{formatoMoneda(v.itbis)}</dd>
              </div>
              <div className="totales__total">
                <dt>Total</dt>
                <dd data-testid="total-venta">{formatoMoneda(v.total)}</dd>
              </div>
            </dl>
          </article>

          <Revision venta={v} />
          {v.estado === 'Pendiente' && (v.puedeAutorizar || v.puedeRechazar) && <Decision venta={v} alRechazar={carga.recargar} />}
        </>
      )}
    </section>
  );
}
