import type { ReactNode } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { Aviso } from '../componentes/Estados';
import { useAuth } from './AuthContext';

interface Props {
  /** Permisos que debe tener el usuario (todos). La API vuelve a exigirlos: esto solo evita pantallas inútiles. */
  permisos?: string[];
  children?: ReactNode;
}

/**
 * Sin sesión, manda al login recordando a dónde quería ir el usuario.
 * Con sesión pero sin permiso, muestra un aviso en lugar de una pantalla que fallaría con 403.
 */
export function RutaProtegida({ permisos = [], children }: Props) {
  const { autenticado, tienePermiso } = useAuth();
  const ubicacion = useLocation();

  if (!autenticado) {
    return <Navigate to="/login" replace state={{ desde: ubicacion.pathname + ubicacion.search }} />;
  }

  if (permisos.length > 0 && !tienePermiso(...permisos)) {
    return (
      <section className="pagina" aria-labelledby="titulo-sin-permiso">
        <h1 id="titulo-sin-permiso">Acceso restringido</h1>
        <Aviso tipo="advertencia" titulo="No tiene permiso para esta sección.">
          Su rol no incluye el permiso necesario. Si cree que es un error, consulte con el administrador.
        </Aviso>
      </section>
    );
  }

  return children ? <>{children}</> : <Outlet />;
}
