import { useState } from 'react';
import { Link } from 'react-router-dom';
import { listarProductos } from '../api/endpoints';
import type { ProductoApi } from '../api/tipos';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { Cargando, ErrorCarga, Vacio } from '../componentes/Estados';
import { Insignia } from '../componentes/Insignia';
import { Paginacion } from '../componentes/Paginacion';
import { formatoMoneda } from '../formato';
import { useCarga, useRetardo } from '../hooks';
import { useCarrito } from '../ventas/CarritoContext';

const TAMANO_PAGINA = 20;

export function EstadoExistencia({ producto }: { producto: ProductoApi }) {
  if (!producto.activo) return <Insignia tono="neutro">Inactivo</Insignia>;
  if (producto.stock <= 0) return <Insignia tono="peligro">Agotado</Insignia>;
  if (producto.stock <= producto.stockMinimo) return <Insignia tono="advertencia">Bajo mínimo</Insignia>;
  return <Insignia tono="exito">Disponible</Insignia>;
}

export function Catalogo() {
  const { http, tienePermiso } = useAuth();
  const { carrito, despachar, incierto } = useCarrito();
  const [busqueda, setBusqueda] = useState('');
  const [soloConStock, setSoloConStock] = useState(false);
  const [pagina, setPagina] = useState(1);
  const q = useRetardo(busqueda, 300);
  const puedeVender = tienePermiso(PERMISOS.ventasCrear, PERMISOS.facturacionEmitir);

  const carga = useCarga(
    (signal) => listarProductos(http, { q, soloConStock, pagina, tamanoPagina: TAMANO_PAGINA }, signal),
    [http, q, soloConStock, pagina],
  );

  const enCarrito = (id: number) => carrito.lineas.find((l) => l.productoId === id)?.cantidad ?? 0;
  const datos = carga.datos;

  return (
    <section className="pagina" aria-labelledby="titulo-catalogo">
      <header className="pagina__encabezado">
        <div>
          <h1 id="titulo-catalogo">Catálogo de productos</h1>
          <p className="texto-tenue">Precios en pesos dominicanos, sin ITBIS.</p>
        </div>
        {tienePermiso(PERMISOS.productosCrear, PERMISOS.categoriasVer) && (
          <Link className="boton boton--primario" to="/productos/nuevo">
            Nuevo producto
          </Link>
        )}
      </header>

      <div className="tarjeta">
        <form className="filtros" role="search" onSubmit={(e) => e.preventDefault()}>
          <div className="campo campo--crecer">
            <label htmlFor="buscar-producto">Buscar</label>
            <input
              id="buscar-producto"
              type="search"
              placeholder="Nombre, SKU o descripción"
              value={busqueda}
              onChange={(e) => {
                setBusqueda(e.target.value);
                setPagina(1);
              }}
            />
          </div>
          <label className="casilla">
            <input
              type="checkbox"
              checked={soloConStock}
              onChange={(e) => {
                setSoloConStock(e.target.checked);
                setPagina(1);
              }}
            />
            Solo con existencia
          </label>
        </form>

        {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}
        {carga.fase === 'cargando' && !datos && <Cargando texto="Cargando productos…" />}

        {datos && datos.items.length === 0 && carga.fase !== 'cargando' && (
          <Vacio titulo="No hay productos que coincidan.">Pruebe con otra búsqueda o quite el filtro de existencia.</Vacio>
        )}

        {datos && datos.items.length > 0 && (
          <div className="tabla-contenedor" aria-busy={carga.fase === 'cargando'}>
            <table className="tabla">
              <caption className="solo-lectores">Productos del catálogo</caption>
              <thead>
                <tr>
                  <th scope="col">SKU</th>
                  <th scope="col">Producto</th>
                  <th scope="col">Categoría</th>
                  <th scope="col" className="num">
                    Precio
                  </th>
                  <th scope="col" className="num">
                    Existencia
                  </th>
                  <th scope="col">Estado</th>
                  {puedeVender && (
                    <th scope="col">
                      <span className="solo-lectores">Acciones</span>
                    </th>
                  )}
                </tr>
              </thead>
              <tbody>
                {datos.items.map((p) => {
                  const cantidad = enCarrito(p.id);
                  const agotado = !p.activo || p.stock <= 0 || cantidad >= p.stock;
                  return (
                    <tr key={p.id}>
                      <td className="mono">{p.sku}</td>
                      <td>
                        <Link to={`/productos/${p.id}`}>{p.nombre}</Link>
                      </td>
                      <td>{p.categoria ?? '—'}</td>
                      <td className="num">{formatoMoneda(p.precio)}</td>
                      <td className="num">{p.stock}</td>
                      <td>
                        <EstadoExistencia producto={p} />
                      </td>
                      {puedeVender && (
                        <td className="acciones">
                          <button
                            type="button"
                            className="boton boton--secundario boton--chico"
                            disabled={agotado || incierto !== null}
                            title={incierto ? 'Hay una venta con resultado incierto: resuélvala en Nueva venta.' : undefined}
                            onClick={() => despachar({ tipo: 'agregar', producto: p })}
                            aria-label={`Agregar ${p.nombre} al carrito`}
                          >
                            {cantidad > 0 ? `Agregar (${cantidad})` : 'Agregar'}
                          </button>
                        </td>
                      )}
                    </tr>
                  );
                })}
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
