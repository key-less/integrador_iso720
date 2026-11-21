import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { descargarFacturaPdf, obtenerFactura } from '../api/endpoints';
import { mensajeDeError } from '../api/errores';
import type { FacturaApi } from '../api/tipos';
import { useAuth } from '../auth/AuthContext';
import { Aviso, Cargando, ErrorCarga, Vacio } from '../componentes/Estados';
import { Insignia, InsigniaDgii, InsigniaFactura } from '../componentes/Insignia';
import { guardarBlob, montoNotaCredito, nombreArchivoPdf, resumenCobro, situacionCobro, tramoAntiguedad, urlSegura } from '../facturas/cobro';
import { TEXTO_METODO_PAGO, TEXTO_TIPO_COMPROBANTE, formatoFecha, formatoFechaHora, formatoMoneda, texto } from '../formato';
import { useCarga } from '../hooks';
import type { EstadoVentaEmitida } from './NuevaVenta';

function SituacionCobro({ factura }: { factura: FacturaApi }) {
  const s = situacionCobro(factura);
  switch (s.tipo) {
    case 'anulada':
      return <Insignia tono="peligro">Anulada</Insignia>;
    case 'pagada':
      return <Insignia tono="exito">Saldada</Insignia>;
    case 'contado':
      return <Insignia tono="advertencia">Pendiente de cobro</Insignia>;
    case 'alDia':
      return (
        <Insignia tono="info">
          Al día · vence en {s.diasParaVencer} {s.diasParaVencer === 1 ? 'día' : 'días'}
        </Insignia>
      );
    case 'venceHoy':
      return <Insignia tono="advertencia">Vence hoy</Insignia>;
    case 'vencida':
      return (
        <Insignia tono="peligro">
          Vencida hace {s.diasVencida} {s.diasVencida === 1 ? 'día' : 'días'} · {tramoAntiguedad(s.diasVencida)}
        </Insignia>
      );
  }
}

function BotonPdf({ factura }: { factura: FacturaApi }) {
  const { http } = useAuth();
  const [estado, setEstado] = useState<{ fase: 'inactivo' | 'descargando' } | { fase: 'error'; error: unknown }>({ fase: 'inactivo' });

  async function descargar() {
    setEstado({ fase: 'descargando' });
    try {
      const pdf = await descargarFacturaPdf(http, factura.id);
      guardarBlob(pdf, nombreArchivoPdf(factura));
      setEstado({ fase: 'inactivo' });
    } catch (error) {
      setEstado({ fase: 'error', error });
    }
  }

  return (
    <>
      <button type="button" className="boton boton--primario" onClick={descargar} disabled={estado.fase === 'descargando'}>
        {estado.fase === 'descargando' ? 'Preparando PDF…' : 'Descargar PDF'}
      </button>
      {estado.fase === 'error' && (
        <div className="encabezado-factura__error">
          <Aviso tipo="error" titulo="No se pudo descargar el PDF.">
            <p>{mensajeDeError(estado.error)}</p>
          </Aviso>
        </div>
      )}
    </>
  );
}

export function Factura() {
  const { id } = useParams();
  const facturaId = Number(id);
  const idValido = Number.isInteger(facturaId) && facturaId > 0;
  const { http } = useAuth();
  const ubicacion = useLocation();
  const recienEmitida = (ubicacion.state as EstadoVentaEmitida | null)?.venta;
  const avisoRef = useRef<HTMLDivElement>(null);

  const carga = useCarga(
    (signal) => (idValido ? obtenerFactura(http, facturaId, signal) : Promise.reject(new Error('Identificador no válido.'))),
    [http, facturaId, idValido],
  );

  // Al llegar desde la venta, el foco va al aviso de confirmación para que el lector de pantalla lo anuncie.
  useEffect(() => {
    if (recienEmitida) avisoRef.current?.focus();
  }, [recienEmitida]);

  if (!idValido) {
    return (
      <section className="pagina">
        <Aviso tipo="advertencia" titulo="El identificador de la factura no es válido." />
      </section>
    );
  }

  const f = carga.datos;
  const comprobante = f?.comprobante ?? null;
  const encf = comprobante?.encf ?? f?.encf ?? null;
  const consulta = urlSegura(comprobante?.urlConsulta);
  const cobro = f ? resumenCobro(f) : null;

  return (
    <section className="pagina" aria-labelledby="titulo-factura">
      <nav className="migas no-imprimir" aria-label="Ruta de navegación">
        <Link to="/facturas">Facturas</Link> <span aria-hidden="true">/</span> <span>{f?.numeroFactura ?? `Factura ${facturaId}`}</span>
      </nav>

      {recienEmitida && (
        <Aviso ref={avisoRef} tipo={recienEmitida.esReintento ? 'info' : 'exito'} titulo={recienEmitida.esReintento ? 'La venta ya estaba registrada.' : 'Venta registrada y factura emitida.'}>
          <p>
            {recienEmitida.mensaje ||
              (recienEmitida.esReintento
                ? 'El servidor reconoció la operación y devolvió la factura original; no se facturó dos veces.'
                : 'La factura electrónica quedó registrada.')}
          </p>
          <p>
            Venta <strong>{recienEmitida.numeroVenta}</strong> · Total oficial <strong>{formatoMoneda(recienEmitida.total)}</strong>
          </p>
        </Aviso>
      )}

      {carga.fase === 'cargando' && !f && <Cargando texto="Cargando factura…" />}
      {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}

      {f && cobro && (
        <article className="factura tarjeta">
          <header className="encabezado-factura">
            <div>
              <p className="texto-tenue">{texto(TEXTO_TIPO_COMPROBANTE, f.tipoComprobante)}</p>
              <h1 id="titulo-factura">Factura {f.numeroFactura}</h1>
              <p className="encabezado-factura__encf">
                e-NCF <span className="mono fuerte">{encf ?? 'sin asignar'}</span>
              </p>
              <div className="encabezado-factura__insignias">
                <InsigniaFactura estado={f.estado} />
                <InsigniaDgii estado={comprobante?.estadoDgii ?? null} />
                <SituacionCobro factura={f} />
              </div>
            </div>
            <div className="encabezado-factura__acciones no-imprimir">
              <BotonPdf factura={f} />
              <button type="button" className="boton boton--secundario" onClick={() => window.print()}>
                Imprimir
              </button>
            </div>
          </header>

          <div className="factura__bloques">
            <section aria-labelledby="titulo-cliente-factura">
              <h2 id="titulo-cliente-factura" className="factura__subtitulo">
                Cliente
              </h2>
              <p className="fuerte">{f.cliente.nombre}</p>
              <p className="texto-tenue mono">{f.cliente.documento}</p>
            </section>
            <section aria-labelledby="titulo-datos-factura">
              <h2 id="titulo-datos-factura" className="factura__subtitulo">
                Datos de la factura
              </h2>
              <dl className="datos datos--compactos">
                <div>
                  <dt>Emisión</dt>
                  <dd>{formatoFecha(f.fechaEmision)}</dd>
                </div>
                <div>
                  <dt>Vencimiento</dt>
                  <dd>{f.fechaVencimiento ? formatoFecha(f.fechaVencimiento) : 'Contado'}</dd>
                </div>
                <div>
                  <dt>Forma de pago</dt>
                  <dd>{texto(TEXTO_METODO_PAGO, f.metodoPago)}</dd>
                </div>
                <div>
                  <dt>Vendedor</dt>
                  <dd>{f.vendedor || '—'}</dd>
                </div>
              </dl>
            </section>
            <section aria-labelledby="titulo-dgii" className="factura__dgii">
              <h2 id="titulo-dgii" className="factura__subtitulo">
                Comprobante electrónico (DGII)
              </h2>
              {comprobante ? (
                <dl className="datos datos--compactos">
                  <div>
                    <dt>Estado</dt>
                    <dd>
                      <InsigniaDgii estado={comprobante.estadoDgii} />
                    </dd>
                  </div>
                  <div>
                    <dt>TrackId</dt>
                    <dd className="mono">{comprobante.trackId ?? '—'}</dd>
                  </div>
                  <div>
                    <dt>Código de seguridad</dt>
                    <dd className="mono">{comprobante.codigoSeguridad ?? '—'}</dd>
                  </div>
                  <div>
                    <dt>Firmado</dt>
                    <dd>{formatoFechaHora(comprobante.fechaFirma)}</dd>
                  </div>
                </dl>
              ) : (
                <p className="texto-tenue">El comprobante electrónico todavía no se ha generado.</p>
              )}
              {consulta && (
                <p className="no-imprimir">
                  <a href={consulta} target="_blank" rel="noopener noreferrer">
                    Consultar el e-CF en la DGII
                  </a>
                </p>
              )}
              {comprobante?.estadoDgii === 'Rechazado' && (
                <Aviso tipo="error" titulo="La DGII rechazó este comprobante.">
                  Un e-CF rechazado no tiene validez fiscal. Avise a facturación para corregirlo y emitir la nota correspondiente.
                </Aviso>
              )}
            </section>
          </div>

          <div className="tabla-contenedor">
            <table className="tabla">
              <caption className="solo-lectores">Detalle de la factura</caption>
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
                    Descuento
                  </th>
                  <th scope="col" className="num">
                    ITBIS
                  </th>
                  <th scope="col" className="num">
                    Importe
                  </th>
                </tr>
              </thead>
              <tbody>
                {f.lineas.map((l, i) => (
                  <tr key={`${l.producto}-${i}`}>
                    <td>{l.producto}</td>
                    <td className="num">{l.cantidad}</td>
                    <td className="num">{formatoMoneda(l.precioUnitario)}</td>
                    <td className="num">{l.descuento > 0 ? `−${formatoMoneda(l.descuento)}` : '—'}</td>
                    <td className="num">{formatoMoneda(l.itbis)}</td>
                    <td className="num">{formatoMoneda(l.total)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="factura__pie">
            <p className="nota">El ITBIS por línea es informativo; el ITBIS de la factura se calcula sobre el subtotal.</p>
            <dl className="totales totales--factura">
              <div>
                <dt>Subtotal</dt>
                <dd>{formatoMoneda(f.subTotal)}</dd>
              </div>
              <div>
                <dt>Descuentos</dt>
                <dd>−{formatoMoneda(f.descuentoTotal)}</dd>
              </div>
              <div>
                <dt>ITBIS</dt>
                <dd>{formatoMoneda(f.itbis)}</dd>
              </div>
              <div className="totales__total">
                <dt>Total</dt>
                <dd data-testid="total-factura">{formatoMoneda(f.total)}</dd>
              </div>
              <div>
                <dt>Cobrado</dt>
                <dd>{formatoMoneda(cobro.cobrado)}</dd>
              </div>
              {cobro.acreditado > 0 && (
                <div>
                  <dt>Notas de crédito</dt>
                  <dd>−{formatoMoneda(cobro.acreditado)}</dd>
                </div>
              )}
              <div className="totales__saldo">
                <dt>Saldo pendiente</dt>
                <dd>{formatoMoneda(f.saldoPendiente)}</dd>
              </div>
            </dl>
          </div>
          {!cobro.cuadra && (
            <Aviso tipo="advertencia" titulo="Los movimientos no cuadran con el saldo.">
              Total menos cobros y notas de crédito no coincide con el saldo pendiente que informa el servidor. Puede deberse a
              un saldo a favor del cliente; si no es el caso, avise a contabilidad.
            </Aviso>
          )}

          <section aria-labelledby="titulo-pagos" className="factura__seccion">
            <h2 id="titulo-pagos" className="factura__subtitulo">
              Cobros y recibos
            </h2>
            {f.pagos.length === 0 ? (
              <Vacio titulo="Sin cobros registrados." />
            ) : (
              <div className="tabla-contenedor">
                <table className="tabla">
                  <caption className="solo-lectores">Cobros aplicados a la factura</caption>
                  <thead>
                    <tr>
                      <th scope="col">Recibo</th>
                      <th scope="col">Fecha</th>
                      <th scope="col">Método</th>
                      <th scope="col">Referencia</th>
                      <th scope="col" className="num">
                        Monto
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {f.pagos.map((p, i) => (
                      <tr key={p.id ?? i}>
                        <td className="mono">{p.numeroRecibo ?? '—'}</td>
                        <td>{formatoFecha(p.fechaPago ?? p.fecha)}</td>
                        <td>{texto(TEXTO_METODO_PAGO, p.metodoPago ?? p.metodo)}</td>
                        <td>{p.referencia || '—'}</td>
                        <td className="num">{formatoMoneda(p.monto)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section aria-labelledby="titulo-notas" className="factura__seccion">
            <h2 id="titulo-notas" className="factura__subtitulo">
              Notas de crédito
            </h2>
            {f.notasCredito.length === 0 ? (
              <Vacio titulo="Sin notas de crédito." />
            ) : (
              <div className="tabla-contenedor">
                <table className="tabla">
                  <caption className="solo-lectores">Notas de crédito que modifican la factura</caption>
                  <thead>
                    <tr>
                      <th scope="col">Número</th>
                      <th scope="col">e-NCF</th>
                      <th scope="col">Fecha</th>
                      <th scope="col">Motivo</th>
                      <th scope="col" className="num">
                        Monto
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {f.notasCredito.map((n, i) => (
                      <tr key={n.id ?? i}>
                        <td className="mono">{n.numeroNotaCredito ?? n.numero ?? '—'}</td>
                        <td className="mono">{n.encf ?? '—'}</td>
                        <td>{formatoFecha(n.fechaEmision ?? n.fecha)}</td>
                        <td>{n.motivo || '—'}</td>
                        <td className="num">{formatoMoneda(montoNotaCredito(n))}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </article>
      )}
    </section>
  );
}
