import { NavLink, Outlet } from 'react-router-dom';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { API_URL, URL_SISTEMA_COMPLETO } from '../config';
import { useCarrito } from '../ventas/CarritoContext';

export function Marca({ claro = false }: { claro?: boolean }) {
  return (
    <span className={`marca${claro ? ' marca--clara' : ''}`}>
      <svg className="marca__logo" viewBox="0 0 32 32" aria-hidden="true" focusable="false">
        <rect width="32" height="32" rx="7" fill="currentColor" />
        <path d="M9 23V9h2.6l7.2 9.6V9H21v14h-2.6l-7.2-9.6V23z" fill="var(--marca-letra)" />
        <circle cx="24.5" cy="8" r="2.5" fill="var(--nt-acento)" />
      </svg>
      <span className="marca__nombre">NovaTech</span>
      <span className="marca__producto">Ventas</span>
    </span>
  );
}

/** Estructura común: cabecera con la marca y la navegación, contenido y pie. */
export function Layout() {
  const { usuario, salir, tienePermiso } = useAuth();
  const { carrito } = useCarrito();
  const articulos = carrito.lineas.reduce((n, l) => n + l.cantidad, 0);
  const puedeVender = tienePermiso(PERMISOS.ventasCrear);

  return (
    <div className="app">
      <a className="saltar" href="#contenido">
        Saltar al contenido
      </a>
      <header className="cabecera">
        <div className="cabecera__interior">
          <NavLink to="/catalogo" className="cabecera__marca" aria-label="NovaTech Ventas, ir al catálogo">
            <Marca claro />
          </NavLink>
          <nav className="navegacion" aria-label="Principal">
            <NavLink to="/catalogo">Catálogo</NavLink>
            {puedeVender && (
              <NavLink to="/ventas/nueva">
                Nueva venta
                {articulos > 0 && (
                  <span className="navegacion__contador" aria-label={`${articulos} ${articulos === 1 ? 'artículo' : 'artículos'} en el carrito`}>
                    {articulos}
                  </span>
                )}
              </NavLink>
            )}
            {tienePermiso(PERMISOS.ventasVerPropias) && (
              <NavLink to="/ventas" end>
                {tienePermiso(PERMISOS.ventasAutorizar) ? 'Por autorizar' : 'Mis ventas'}
              </NavLink>
            )}
            {tienePermiso(PERMISOS.facturacionVer) && <NavLink to="/facturas">Facturas</NavLink>}
            {tienePermiso(PERMISOS.clientesCrear) && <NavLink to="/clientes/nuevo">Nuevo cliente</NavLink>}
            <a className="navegacion__externo" href={URL_SISTEMA_COMPLETO}>
              Sistema completo
              <svg viewBox="0 0 16 16" width="12" height="12" aria-hidden="true" focusable="false">
                <path d="M9 2h5v5M14 2 7 9M12 10v4H2V4h4" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </a>
          </nav>
          {usuario && (
            <div className="cabecera__usuario">
              <span className="cabecera__nombre">
                {usuario.nombre}
                <span className="cabecera__rol">{usuario.rol}</span>
              </span>
              <button type="button" className="boton boton--fantasma" onClick={salir}>
                Cerrar sesión
              </button>
            </div>
          )}
        </div>
      </header>
      <main id="contenido" className="contenido" tabIndex={-1}>
        <Outlet />
      </main>
      <footer className="pie">
        <span>NovaTech · Cliente web de ventas y facturación electrónica</span>
        <span className="texto-tenue">API: {API_URL}</span>
      </footer>
    </div>
  );
}
