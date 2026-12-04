import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { destinoSeguro } from '../auth/inicioSesionUnico';
import { Aviso } from '../componentes/Estados';
import { Marca } from '../componentes/Layout';

/** Estructura de las pantallas de acceso: el mismo panel de marca que el login de la Web. */
export function PantallaAcceso({ children }: { children: ReactNode }) {
  return (
    <div className="login">
      <aside className="login__marca">
        <Marca claro />
        <p className="login__lema">Ventas y facturación electrónica e-CF, desde cualquier navegador.</p>
        <ul className="login__puntos">
          <li>Catálogo con disponibilidad en tiempo real</li>
          <li>Facturas con e-NCF y estado ante la DGII</li>
          <li>Ventas idempotentes: un doble clic no factura dos veces</li>
        </ul>
      </aside>
      <main className="login__panel" id="contenido">
        <div className="tarjeta login__formulario">{children}</div>
      </main>
    </div>
  );
}

/**
 * La SPA no tiene formulario de contraseña: el login es único y vive en la Web de NovaTech.
 * Sin aviso pendiente, redirige de inmediato; tras un vencimiento o un 401 explica qué pasó y espera la acción.
 */
export function Login() {
  const { autenticado, iniciarSesion, aviso, saliendo } = useAuth();
  const ubicacion = useLocation();
  const destino = destinoSeguro((ubicacion.state as { desde?: string } | null)?.desde);
  const [redirigiendo, setRedirigiendo] = useState(false);
  const iniciado = useRef(false);

  useEffect(() => {
    if (autenticado || aviso || saliendo || iniciado.current) return;
    iniciado.current = true;
    setRedirigiendo(true);
    void iniciarSesion(destino);
  }, [autenticado, aviso, saliendo, iniciarSesion, destino]);

  if (autenticado) return <Navigate to={destino} replace />;

  if (saliendo)
    return (
      <PantallaAcceso>
        <h1>Cerrando sesión</h1>
        <p className="cargando" role="status">
          <span className="cargando__giro" aria-hidden="true" />
          Abriendo NovaTech para confirmar el cierre…
        </p>
      </PantallaAcceso>
    );

  return (
    <PantallaAcceso>
      <h1>Iniciar sesión</h1>
      {aviso && <Aviso tipo="advertencia" titulo={aviso} />}
      <p className="texto-tenue">El acceso es el mismo de NovaTech: se usa la sesión abierta en la gestión o se piden sus credenciales allí.</p>
      <button
        type="button"
        className="boton boton--primario boton--bloque"
        disabled={redirigiendo}
        onClick={() => {
          setRedirigiendo(true);
          void iniciarSesion(destino);
        }}
      >
        {redirigiendo ? 'Abriendo NovaTech…' : 'Continuar con NovaTech'}
      </button>
    </PantallaAcceso>
  );
}
