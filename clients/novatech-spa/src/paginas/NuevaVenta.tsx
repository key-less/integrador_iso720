import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { buscarClientes, crearVenta, listarProductos } from '../api/endpoints';
import { ApiError, ErrorRed } from '../api/errores';
import type { ClienteApi, MetodoPago, VentaRespuesta } from '../api/tipos';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { EntradaNumero } from '../componentes/EntradaNumero';
import { Aviso, Cargando, DetalleError, ErrorCarga, Vacio } from '../componentes/Estados';
import { Insignia } from '../componentes/Insignia';
import { MAXIMO_DIAS_CREDITO, MAXIMO_LINEAS, TASA_ITBIS_REFERENCIA, descuentoMaximoPorRol } from '../config';
import { TEXTO_METODO_PAGO, TEXTO_TIPO_COMPROBANTE, TEXTO_TIPO_DOCUMENTO, formatoMoneda, texto } from '../formato';
import { useCarga, useRetardo } from '../hooks';
import { avisosCredito, avisosLineas, calcularLinea, calcularTotales, cantidadMaxima, lineasSolicitud } from '../ventas/carrito';
import { useCarrito } from '../ventas/CarritoContext';

const METODOS: MetodoPago[] = ['Efectivo', 'Tarjeta', 'Transferencia', 'Credito'];

/** Estado navegable que recibe la pantalla de la factura al terminar una venta. */
export interface EstadoVentaEmitida {
  venta: VentaRespuesta;
}

type Envio =
  | { fase: 'inactivo' }
  | { fase: 'enviando' }
  /** El servidor respondió que no (4xx): nada se registró; se puede corregir y reenviar. */
  | { fase: 'rechazado'; error: unknown }
  /** Sin respuesta o 5xx: no sabemos si se registró. Solo se permite reintentar con la misma clave. */
  | { fase: 'incierto'; error: unknown };

// ── Selección del cliente ───────────────────────────────────────────────────

function TarjetaCliente({ cliente, alCambiar, bloqueado }: { cliente: ClienteApi; alCambiar(): void; bloqueado: boolean }) {
  return (
    <div className="cliente-elegido">
      <div>
        <p className="cliente-elegido__nombre">{cliente.razonSocial || cliente.nombre}</p>
        <p className="texto-tenue">
          {texto(TEXTO_TIPO_DOCUMENTO, cliente.tipoDocumento)} {cliente.numeroDocumento} ·{' '}
          {texto(TEXTO_TIPO_COMPROBANTE, cliente.tipoComprobante)}
        </p>
        {cliente.tieneCuentasVencidas && <Insignia tono="peligro">Tiene cuentas vencidas</Insignia>}
      </div>
      <dl className="datos datos--compactos">
        <div>
          <dt>Límite de crédito</dt>
          <dd className="num">{formatoMoneda(cliente.limiteCredito)}</dd>
        </div>
        <div>
          <dt>Saldo pendiente</dt>
          <dd className="num">{formatoMoneda(cliente.saldoPendiente)}</dd>
        </div>
        <div>
          <dt>Crédito disponible</dt>
          <dd className="num fuerte">{formatoMoneda(cliente.creditoDisponible)}</dd>
        </div>
      </dl>
      <button type="button" className="boton boton--fantasma-oscuro" onClick={alCambiar} disabled={bloqueado}>
        Cambiar cliente
      </button>
    </div>
  );
}

function BuscadorClientes({ alElegir }: { alElegir(c: ClienteApi): void }) {
  const { http } = useAuth();
  const [busqueda, setBusqueda] = useState('');
  const q = useRetardo(busqueda, 300);
  const carga = useCarga((signal) => buscarClientes(http, q, 1, signal), [http, q]);
  const datos = carga.datos;

  return (
    <div>
      <div className="campo">
        <label htmlFor="buscar-cliente">Buscar cliente</label>
        <input
          id="buscar-cliente"
          type="search"
          placeholder="Nombre, razón social o documento"
          value={busqueda}
          onChange={(e) => setBusqueda(e.target.value)}
          aria-controls="resultados-clientes"
        />
      </div>
      {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}
      {carga.fase === 'cargando' && !datos && <Cargando texto="Buscando clientes…" />}
      {datos && datos.items.length === 0 && <Vacio titulo="No se encontraron clientes." />}
      {datos && datos.items.length > 0 && (
        <ul id="resultados-clientes" className="lista-elegir" aria-label="Clientes encontrados" aria-busy={carga.fase === 'cargando'}>
          {datos.items.map((c) => (
            <li key={c.id}>
              <button type="button" className="lista-elegir__opcion" onClick={() => alElegir(c)}>
                <span>
                  <span className="lista-elegir__titulo">{c.razonSocial || c.nombre}</span>
                  <span className="texto-tenue">
                    {texto(TEXTO_TIPO_DOCUMENTO, c.tipoDocumento)} {c.numeroDocumento}
                  </span>
                </span>
                <span className="lista-elegir__extra">
                  <span className="texto-tenue">Crédito disponible</span>
                  <span className="num">{formatoMoneda(c.creditoDisponible)}</span>
                  {c.tieneCuentasVencidas && <Insignia tono="peligro">Vencidas</Insignia>}
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

// ── Búsqueda rápida de productos ───────────────────────────────────────────

function AgregarProducto() {
  const { http } = useAuth();
  const { carrito, despachar } = useCarrito();
  const [busqueda, setBusqueda] = useState('');
  const q = useRetardo(busqueda.trim(), 300);
  const buscar = q.length >= 2;
  const carga = useCarga(
    (signal) => (buscar ? listarProductos(http, { q, soloConStock: true, tamanoPagina: 5 }, signal) : Promise.resolve(null)),
    [http, q, buscar],
  );
  const lleno = carrito.lineas.length >= MAXIMO_LINEAS;

  return (
    <div className="agregar-producto">
      <div className="campo">
        <label htmlFor="buscar-producto-venta">Agregar producto</label>
        <input
          id="buscar-producto-venta"
          type="search"
          placeholder="Escriba al menos 2 letras del nombre o SKU"
          value={busqueda}
          onChange={(e) => setBusqueda(e.target.value)}
          disabled={lleno}
        />
        {lleno && <p className="campo__ayuda">Una venta admite hasta {MAXIMO_LINEAS} productos distintos.</p>}
      </div>
      {buscar && carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}
      {buscar && carga.datos && carga.datos.items.length === 0 && <p className="texto-tenue">Sin coincidencias con existencia.</p>}
      {buscar && carga.datos && carga.datos.items.length > 0 && (
        <ul className="lista-elegir lista-elegir--compacta" aria-label="Productos encontrados">
          {carga.datos.items.map((p) => (
            <li key={p.id}>
              <button
                type="button"
                className="lista-elegir__opcion"
                onClick={() => {
                  despachar({ tipo: 'agregar', producto: p });
                  setBusqueda('');
                }}
              >
                <span>
                  <span className="lista-elegir__titulo">{p.nombre}</span>
                  <span className="texto-tenue mono">{p.sku}</span>
                </span>
                <span className="lista-elegir__extra">
                  <span className="num">{formatoMoneda(p.precio)}</span>
                  <span className="texto-tenue">{p.stock} disp.</span>
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

// ── Pantalla ───────────────────────────────────────────────────────────────

export function NuevaVenta() {
  const { http, usuario, tienePermiso } = useAuth();
  const { carrito, despachar, registrarFactura, intento, incierto, marcarIncierto } = useCarrito();
  const navegar = useNavigate();
  const enviandoRef = useRef(false);
  const [envio, setEnvio] = useState<Envio>(incierto ? { fase: 'incierto', error: incierto.error } : { fase: 'inactivo' });
  const [buscandoCliente, setBuscandoCliente] = useState(carrito.cliente === null);
  const avisoRef = useRef<HTMLDivElement>(null);

  const totales = calcularTotales(carrito.lineas, TASA_ITBIS_REFERENCIA);
  const descuentoMaximo = descuentoMaximoPorRol(usuario?.rol);
  const avisos = [...avisosLineas(carrito.lineas, descuentoMaximo), ...avisosCredito(carrito.cliente, carrito.metodoPago, totales.total)];
  const bloqueado = envio.fase === 'enviando' || envio.fase === 'incierto';
  const puedeBuscarClientes = tienePermiso(PERMISOS.clientesVer);
  const listo = carrito.cliente !== null && carrito.lineas.length > 0;

  useEffect(() => {
    if (envio.fase === 'rechazado' || envio.fase === 'incierto') avisoRef.current?.focus();
  }, [envio]);

  async function emitir() {
    if (!carrito.cliente || carrito.lineas.length === 0 || enviandoRef.current) return;
    // Doble protección contra el doble clic: el botón se deshabilita y, además, la ref corta envíos simultáneos.
    enviandoRef.current = true;
    const claveOperacion = intento.claveParaEnvio();
    setEnvio({ fase: 'enviando' });
    try {
      const venta = await crearVenta(http, {
        claveOperacion,
        clienteId: carrito.cliente.id,
        metodoPago: carrito.metodoPago,
        diasCredito: carrito.metodoPago === 'Credito' ? carrito.diasCredito : undefined,
        lineas: lineasSolicitud(carrito.lineas),
      });
      intento.registrar('exito');
      marcarIncierto(null);
      registrarFactura({
        facturaId: venta.facturaId,
        numeroFactura: venta.numeroFactura,
        encf: venta.encf,
        total: venta.total,
        emitidaEn: new Date().toISOString(),
      });
      despachar({ tipo: 'vaciar' });
      const estado: EstadoVentaEmitida = { venta };
      navegar(`/facturas/${venta.facturaId}`, { state: estado });
    } catch (error) {
      const definitivo = error instanceof ApiError && error.status < 500;
      intento.registrar(definitivo ? 'rechazo' : 'incierto');
      marcarIncierto(definitivo ? null : { error });
      setEnvio(definitivo ? { fase: 'rechazado', error } : { fase: 'incierto', error });
    } finally {
      enviandoRef.current = false;
    }
  }

  function descartarIntento() {
    intento.descartar();
    marcarIncierto(null);
    setEnvio({ fase: 'inactivo' });
  }

  return (
    <section className="pagina" aria-labelledby="titulo-venta">
      <header className="pagina__encabezado">
        <div>
          <h1 id="titulo-venta">Nueva venta</h1>
          <p className="texto-tenue">La factura electrónica (e-CF) se emite al confirmar.</p>
        </div>
        {carrito.lineas.length > 0 && !bloqueado && (
          <button type="button" className="boton boton--fantasma-oscuro" onClick={() => despachar({ tipo: 'vaciar' })}>
            Vaciar venta
          </button>
        )}
      </header>

      {envio.fase === 'rechazado' && (
        <Aviso
          ref={avisoRef}
          tipo="error"
          titulo={envio.error instanceof ApiError ? envio.error.explicacion : 'La venta no se registró.'}
        >
          <DetalleError error={envio.error} />
          <p className="texto-tenue">La venta no se registró. Corrija lo indicado y vuelva a emitirla.</p>
        </Aviso>
      )}

      {envio.fase === 'incierto' && (
        <Aviso
          ref={avisoRef}
          tipo="advertencia"
          titulo="No sabemos si la venta se registró."
          acciones={
            <>
              <button type="button" className="boton boton--primario" onClick={emitir}>
                Reintentar envío
              </button>
              <button type="button" className="boton boton--secundario" onClick={descartarIntento}>
                Descartar y editar
              </button>
            </>
          }
        >
          <p>{envio.error instanceof ErrorRed ? envio.error.message : envio.error instanceof ApiError ? envio.error.explicacion : 'Error inesperado.'}</p>
          <p>
            Reintentar es seguro: se envía la misma operación y, si ya se había registrado, el servidor devuelve la factura original sin
            duplicarla. El carrito queda bloqueado hasta confirmar el resultado.
          </p>
        </Aviso>
      )}

      <div className="venta">
        <div className="venta__principal">
          <fieldset className="tarjeta" disabled={bloqueado}>
            <legend className="tarjeta__titulo">1. Cliente</legend>
            {!puedeBuscarClientes ? (
              <Aviso tipo="advertencia" titulo="Su rol no permite consultar clientes." />
            ) : carrito.cliente && !buscandoCliente ? (
              <TarjetaCliente cliente={carrito.cliente} alCambiar={() => setBuscandoCliente(true)} bloqueado={bloqueado} />
            ) : (
              <BuscadorClientes
                alElegir={(c) => {
                  despachar({ tipo: 'cliente', cliente: c });
                  setBuscandoCliente(false);
                }}
              />
            )}
          </fieldset>

          <fieldset className="tarjeta" disabled={bloqueado}>
            <legend className="tarjeta__titulo">2. Productos</legend>
            <AgregarProducto />
            {carrito.lineas.length === 0 ? (
              <Vacio titulo="El carrito está vacío.">
                Agregue productos con el buscador o desde el <Link to="/catalogo">catálogo</Link>.
              </Vacio>
            ) : (
              <div className="tabla-contenedor">
                <table className="tabla tabla--carrito">
                  <caption className="solo-lectores">Productos de la venta</caption>
                  <thead>
                    <tr>
                      <th scope="col">Producto</th>
                      <th scope="col" className="num">
                        Precio
                      </th>
                      <th scope="col" className="num">
                        Cantidad
                      </th>
                      <th scope="col" className="num">
                        Desc. %
                      </th>
                      <th scope="col" className="num">
                        Importe
                      </th>
                      <th scope="col">
                        <span className="solo-lectores">Quitar</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {carrito.lineas.map((l) => {
                      const t = calcularLinea(l, TASA_ITBIS_REFERENCIA);
                      return (
                        <tr key={l.productoId}>
                          <td>
                            <span className="fuerte">{l.nombre}</span>
                            <span className="texto-tenue mono bloque">{l.sku}</span>
                          </td>
                          <td className="num">{formatoMoneda(l.precio)}</td>
                          <td className="num">
                            <label className="solo-lectores" htmlFor={`cant-${l.productoId}`}>
                              Cantidad de {l.nombre}
                            </label>
                            <EntradaNumero
                              id={`cant-${l.productoId}`}
                              className="entrada-numero"
                              min={1}
                              max={cantidadMaxima(l)}
                              valor={l.cantidad}
                              alCambiar={(cantidad) => despachar({ tipo: 'cantidad', productoId: l.productoId, cantidad })}
                            />
                          </td>
                          <td className="num">
                            <label className="solo-lectores" htmlFor={`desc-${l.productoId}`}>
                              Descuento en porcentaje de {l.nombre}
                            </label>
                            <EntradaNumero
                              id={`desc-${l.productoId}`}
                              className="entrada-numero"
                              entero={false}
                              min={0}
                              max={100}
                              step={0.5}
                              valor={l.descuentoPorcentaje}
                              alCambiar={(porcentaje) => despachar({ tipo: 'descuento', productoId: l.productoId, porcentaje })}
                            />
                          </td>
                          <td className="num">
                            {formatoMoneda(t.subTotal)}
                            {t.descuento > 0 && <span className="texto-tenue bloque">−{formatoMoneda(t.descuento)}</span>}
                          </td>
                          <td className="acciones">
                            <button
                              type="button"
                              className="boton boton--icono"
                              onClick={() => despachar({ tipo: 'quitar', productoId: l.productoId })}
                              aria-label={`Quitar ${l.nombre}`}
                              title="Quitar"
                            >
                              ×
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
            {descuentoMaximo > 0 && <p className="campo__ayuda">Descuento máximo para su rol: {descuentoMaximo} % por línea.</p>}
          </fieldset>

          <fieldset className="tarjeta" disabled={bloqueado}>
            <legend className="tarjeta__titulo">3. Forma de pago</legend>
            <div className="opciones-pago" role="radiogroup" aria-label="Método de pago">
              {METODOS.map((m) => (
                <label key={m} className={`opcion-pago${carrito.metodoPago === m ? ' opcion-pago--activa' : ''}`}>
                  <input
                    type="radio"
                    name="metodo-pago"
                    value={m}
                    checked={carrito.metodoPago === m}
                    onChange={() => despachar({ tipo: 'metodoPago', metodo: m })}
                  />
                  {TEXTO_METODO_PAGO[m]}
                </label>
              ))}
            </div>
            {carrito.metodoPago === 'Credito' && (
              <div className="campo campo--corto">
                <label htmlFor="dias-credito">Días de crédito</label>
                <EntradaNumero
                  id="dias-credito"
                  min={1}
                  max={MAXIMO_DIAS_CREDITO}
                  valor={carrito.diasCredito}
                  alCambiar={(dias) => despachar({ tipo: 'diasCredito', dias })}
                  aria-describedby="ayuda-dias"
                />
                <p id="ayuda-dias" className="campo__ayuda">
                  Entre 1 y {MAXIMO_DIAS_CREDITO} días. La factura vencerá al final del plazo.
                </p>
              </div>
            )}
          </fieldset>
        </div>

        <aside className="venta__resumen tarjeta" aria-labelledby="titulo-resumen">
          <h2 id="titulo-resumen" className="tarjeta__titulo">
            Resumen
          </h2>
          <dl className="totales">
            <div>
              <dt>Artículos</dt>
              <dd>{totales.cantidadArticulos}</dd>
            </div>
            <div>
              <dt>Bruto</dt>
              <dd>{formatoMoneda(totales.bruto)}</dd>
            </div>
            <div>
              <dt>Descuentos</dt>
              <dd>−{formatoMoneda(totales.descuento)}</dd>
            </div>
            <div>
              <dt>Subtotal</dt>
              <dd>{formatoMoneda(totales.subTotal)}</dd>
            </div>
            <div>
              <dt>ITBIS (18 %)</dt>
              <dd>{formatoMoneda(totales.itbis)}</dd>
            </div>
            <div className="totales__total">
              <dt>Total estimado</dt>
              <dd data-testid="total-estimado">{formatoMoneda(totales.total)}</dd>
            </div>
          </dl>
          <p className="nota">
            Total de referencia. El total oficial lo calcula el servidor al emitir la factura, con el precio y la tasa vigentes.
          </p>

          {avisos.length > 0 && (
            <Aviso tipo="advertencia" titulo="Revise antes de emitir">
              <ul className="aviso__lista">
                {avisos.map((a) => (
                  <li key={a}>{a}</li>
                ))}
              </ul>
            </Aviso>
          )}

          <button
            type="button"
            className="boton boton--primario boton--bloque boton--grande"
            onClick={emitir}
            disabled={!listo || bloqueado}
            aria-describedby={!listo ? 'ayuda-emitir' : undefined}
          >
            {envio.fase === 'enviando' ? 'Emitiendo factura…' : 'Emitir factura'}
          </button>
          {!listo && (
            <p id="ayuda-emitir" className="campo__ayuda">
              Elija un cliente y agregue al menos un producto.
            </p>
          )}
        </aside>
      </div>
    </section>
  );
}
