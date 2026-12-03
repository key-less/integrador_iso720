import { useState } from 'react';
import { Link } from 'react-router-dom';
import { listarCategorias, listarProductos, type EstadoProducto, type ExistenciaProducto } from '../api/endpoints';
import type { ProductoApi } from '../api/tipos';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { Cargando, ErrorCarga, Vacio } from '../componentes/Estados';
import { Insignia } from '../componentes/Insignia';
import { Paginacion } from '../componentes/Paginacion';
import { formatoMoneda } from '../formato';
import { useCarga, useRetardo } from '../hooks';
import { useCarrito } from '../ventas/CarritoContext';

const TAMANO_PAGINA = 20;

const ESTADOS: { valor: EstadoProducto; texto: string }[] = [
  { valor: 'Todos', texto: 'Todos' },
  { valor: 'Activos', texto: 'Activos' },
  { valor: 'Inactivos', texto: 'Inactivos (descontinuados)' },
];

const EXISTENCIAS: { valor: ExistenciaProducto; texto: string }[] = [
  { valor: 'Todas', texto: 'Todas' },
  { valor: 'ConStock', texto: 'Con existencia' },
  { valor: 'BajoMinimo', texto: 'Bajo mínimo' },
  { valor: 'Agotados', texto: 'Agotados' },
];

const FILTROS_INICIALES = { categoriaId: '', estado: 'Todos' as EstadoProducto, existencia: 'Todas' as ExistenciaProducto };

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
  // Por defecto se ven también los descontinuados y los agotados (con su insignia), para saber qué no se puede vender.
  const [filtros, setFiltros] = useState(FILTROS_INICIALES);
  const [pagina, setPagina] = useState(1);
  const q = useRetardo(busqueda, 300);
  const puedeVender = tienePermiso(PERMISOS.ventasCrear, PERMISOS.facturacionEmitir);
  const puedeVerCategorias = tienePermiso(PERMISOS.categoriasVer);
  const { categoriaId, estado, existencia } = filtros;

  const carga = useCarga(
    (signal) =>
      listarProductos(
        http,
        { q, categoriaId: categoriaId ? Number(categoriaId) : undefined, estado, existencia, pagina, tamanoPagina: TAMANO_PAGINA },
        signal,
      ),
    [http, q, categoriaId, estado, existencia, pagina],
  );
  // Si la lista de categorías falla, el filtro simplemente no aparece: el catálogo sigue funcionando.
  const categorias = useCarga(
    (signal) => (puedeVerCategorias ? listarCategorias(http, signal) : Promise.resolve(null)),
    [http, puedeVerCategorias],
  );

  const cambiarFiltro = <K extends keyof typeof FILTROS_INICIALES>(clave: K, valor: (typeof FILTROS_INICIALES)[K]) => {
    setFiltros((f) => ({ ...f, [clave]: valor }));
    setPagina(1);
  };
  const hayFiltros =
    busqueda !== '' ||
    categoriaId !== FILTROS_INICIALES.categoriaId ||
    estado !== FILTROS_INICIALES.estado ||
    existencia !== FILTROS_INICIALES.existencia;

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
          {categorias.datos && categorias.datos.length > 0 && (
            <div className="campo">
              <label htmlFor="filtro-categoria">Categoría</label>
              <select id="filtro-categoria" value={categoriaId} onChange={(e) => cambiarFiltro('categoriaId', e.target.value)}>
                <option value="">Todas</option>
                {categorias.datos.map((c) => (
                  <option key={c.id} value={String(c.id)}>
                    {c.nombre}
                  </option>
                ))}
              </select>
            </div>
          )}
          <div className="campo">
            <label htmlFor="filtro-estado">Estado</label>
            <select id="filtro-estado" value={estado} onChange={(e) => cambiarFiltro('estado', e.target.value as EstadoProducto)}>
              {ESTADOS.map((o) => (
                <option key={o.valor} value={o.valor}>
                  {o.texto}
                </option>
              ))}
            </select>
          </div>
          <div className="campo">
            <label htmlFor="filtro-existencia">Existencia</label>
            <select
              id="filtro-existencia"
              value={existencia}
              onChange={(e) => cambiarFiltro('existencia', e.target.value as ExistenciaProducto)}
            >
              {EXISTENCIAS.map((o) => (
                <option key={o.valor} value={o.valor}>
                  {o.texto}
                </option>
              ))}
            </select>
          </div>
          {hayFiltros && (
            <button
              type="button"
              className="boton boton--secundario"
              onClick={() => {
                setBusqueda('');
                setFiltros(FILTROS_INICIALES);
                setPagina(1);
              }}
            >
              Limpiar filtros
            </button>
          )}
        </form>

        {carga.fase === 'error' && <ErrorCarga error={carga.error} alReintentar={carga.recargar} />}
        {carga.fase === 'cargando' && !datos && <Cargando texto="Cargando productos…" />}

        {datos && datos.items.length === 0 && carga.fase !== 'cargando' && (
          <Vacio titulo="No hay productos que coincidan.">Pruebe con otra búsqueda o limpie los filtros.</Vacio>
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
