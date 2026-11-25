import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { obtenerProducto } from '../api/endpoints';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { EntradaNumero } from '../componentes/EntradaNumero';
import { Aviso, Cargando, ErrorCarga } from '../componentes/Estados';
import { formatoMoneda } from '../formato';
import { useCarga } from '../hooks';
import { cantidadMaxima } from '../ventas/carrito';
import { useCarrito } from '../ventas/CarritoContext';
import { EstadoExistencia } from './Catalogo';

export function ProductoDetalle() {
  const { id } = useParams();
  const productoId = Number(id);
  const { http, tienePermiso } = useAuth();
  const { carrito, despachar, incierto } = useCarrito();
  const [cantidad, setCantidad] = useState(1);
  const [agregado, setAgregado] = useState<number | null>(null);
  const puedeVender = tienePermiso(PERMISOS.ventasCrear, PERMISOS.facturacionEmitir);

  const idValido = Number.isInteger(productoId) && productoId > 0;
  const carga = useCarga(
    (signal) => (idValido ? obtenerProducto(http, productoId, signal) : Promise.reject(new Error('Identificador no válido.'))),
    [http, productoId, idValido],
  );

  if (!idValido) {
    return (
      <section className="pagina">
        <Aviso tipo="advertencia" titulo="El identificador del producto no es válido." />
      </section>
    );
  }

  const p = carga.datos;
  const yaEnCarrito = p ? (carrito.lineas.find((l) => l.productoId === p.id)?.cantidad ?? 0) : 0;
  const disponible = p ? Math.max(0, Math.min(p.stock, cantidadMaxima(p)) - yaEnCarrito) : 0;

  return (
    <section className="pagina" aria-labelledby="titulo-producto">
      <nav className="migas" aria-label="Ruta de navegación">
        <Link to="/catalogo">Catálogo</Link> <span aria-hidden="true">/</span> <span>{p?.nombre ?? 'Producto'}</span>
      </nav>

      {carga.fase === 'cargando' && !p && <Cargando texto="Cargando producto…" />}
      {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}

      {p && (
        <div className="detalle-producto">
          <div className="tarjeta">
            <p className="texto-tenue mono">{p.sku}</p>
            <h1 id="titulo-producto">{p.nombre}</h1>
            <p>{p.descripcion || 'Sin descripción.'}</p>
            <dl className="datos">
              <div>
                <dt>Categoría</dt>
                <dd>{p.categoria ?? '—'}</dd>
              </div>
              <div>
                <dt>Existencia</dt>
                <dd>
                  {p.stock} <EstadoExistencia producto={p} />
                </dd>
              </div>
              <div>
                <dt>Existencia mínima</dt>
                <dd>{p.stockMinimo}</dd>
              </div>
            </dl>
          </div>

          <aside className="tarjeta compra" aria-label="Agregar a la venta">
            <p className="compra__precio">{formatoMoneda(p.precio)}</p>
            <p className="texto-tenue">Precio unitario sin ITBIS</p>
            {puedeVender ? (
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  despachar({ tipo: 'agregar', producto: p, cantidad });
                  setAgregado(cantidad);
                  setCantidad(1);
                }}
              >
                <div className="campo">
                  <label htmlFor="cantidad-producto">Cantidad</label>
                  <EntradaNumero
                    id="cantidad-producto"
                    min={1}
                    max={Math.max(1, disponible)}
                    valor={cantidad}
                    disabled={disponible <= 0}
                    alCambiar={setCantidad}
                  />
                  {yaEnCarrito > 0 && <p className="campo__ayuda">Ya tiene {yaEnCarrito} en el carrito.</p>}
                </div>
                <button type="submit" className="boton boton--primario boton--bloque" disabled={!p.activo || disponible <= 0 || incierto !== null}>
                  Agregar al carrito
                </button>
              </form>
            ) : (
              <p className="texto-tenue">Su rol no permite registrar ventas.</p>
            )}
            {agregado !== null && (
              <Aviso tipo="exito" titulo={`Se agregaron ${agregado} al carrito.`}>
                <Link to="/ventas/nueva">Ir a la venta</Link> o <Link to="/catalogo">seguir comprando</Link>.
              </Aviso>
            )}
          </aside>
        </div>
      )}
    </section>
  );
}
