import { useEffect, useRef, useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { ApiError } from '../api/errores';
import { ErrorInicioSesion, useAuth } from '../auth/AuthContext';
import { leerFragmento } from '../auth/inicioSesionUnico';
import { Aviso } from '../componentes/Estados';
import { PantallaAcceso } from './Login';

function mensaje(error: unknown): string {
  if (error instanceof ErrorInicioSesion) return error.message;
  if (error instanceof ApiError) return error.status === 401 ? (error.detalle ?? error.explicacion) : error.explicacion;
  return 'No se pudo completar el inicio de sesión.';
}

/** Regreso desde la Web: canjea el código del fragmento (#) y lo borra de la barra de direcciones. */
export function Sso() {
  const { autenticado, destinoInicio, completarInicioSesion, iniciarSesion } = useAuth();
  const ubicacion = useLocation();
  const navegar = useNavigate();
  const [error, setError] = useState<unknown>(null);
  const avisoRef = useRef<HTMLDivElement>(null);
  const procesado = useRef(false);

  useEffect(() => {
    // StrictMode monta dos veces en desarrollo y el código es de un solo uso; con sesión ya no hay nada que canjear.
    if (procesado.current || autenticado) return;
    procesado.current = true;

    const respuesta = leerFragmento(ubicacion.hash);
    navegar('/sso', { replace: true });
    if (!respuesta) {
      setError(new ErrorInicioSesion('No llegó el código de acceso desde NovaTech.'));
      return;
    }

    completarInicioSesion(respuesta.codigo, respuesta.state).catch(setError);
  }, [autenticado, ubicacion.hash, navegar, completarInicioSesion]);

  useEffect(() => {
    if (error) avisoRef.current?.focus();
  }, [error]);

  if (autenticado) return <Navigate to={destinoInicio} replace />;

  return (
    <PantallaAcceso>
      <h1>Iniciar sesión</h1>
      {error ? (
        <>
          <Aviso ref={avisoRef} tipo="error" titulo="No se pudo iniciar sesión.">
            <p>{mensaje(error)}</p>
          </Aviso>
          <button type="button" className="boton boton--primario boton--bloque" onClick={() => void iniciarSesion('/catalogo')}>
            Intentar de nuevo
          </button>
        </>
      ) : (
        <p className="cargando" role="status">
          <span className="cargando__giro" aria-hidden="true" />
          Verificando el acceso…
        </p>
      )}
    </PantallaAcceso>
  );
}
