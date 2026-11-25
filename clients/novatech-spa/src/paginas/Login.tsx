import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { ApiError } from '../api/errores';
import { useAuth } from '../auth/AuthContext';
import { Aviso } from '../componentes/Estados';
import { Marca } from '../componentes/Layout';

function mensajeLogin(error: unknown): { titulo: string; detalle?: string } {
  if (error instanceof ApiError) {
    if (error.status === 401) return { titulo: 'Correo o contraseña incorrectos.', detalle: error.detalle ?? undefined };
    if (error.status === 429) return { titulo: error.explicacion };
    if (error.status === 400) return { titulo: 'Escriba un correo y una contraseña válidos.', detalle: error.mensajesValidacion.join(' ') };
    return { titulo: error.explicacion, detalle: error.detalle ?? undefined };
  }
  return { titulo: 'No se pudo iniciar sesión.', detalle: error instanceof Error ? error.message : undefined };
}

export function Login() {
  const { autenticado, iniciarSesion, aviso } = useAuth();
  const navegar = useNavigate();
  const ubicacion = useLocation();
  const destino = (ubicacion.state as { desde?: string } | null)?.desde ?? '/catalogo';

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const avisoRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (error) avisoRef.current?.focus();
  }, [error]);

  if (autenticado) return <Navigate to={destino} replace />;

  async function enviar(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setEnviando(true);
    try {
      await iniciarSesion(email.trim(), password);
      navegar(destino, { replace: true });
    } catch (err) {
      setError(err);
      setPassword('');
    } finally {
      setEnviando(false);
    }
  }

  const m = error ? mensajeLogin(error) : null;

  return (
    <div className="login">
      <aside className="login__marca">
        <Marca claro />
        <p className="login__lema">Ventas y facturación electrónica e-CF, desde cualquier navegador.</p>
        <ul className="login__puntos">
          <li>Catálogo con existencia en tiempo real</li>
          <li>Facturas con e-NCF y estado ante la DGII</li>
          <li>Ventas idempotentes: un doble clic no factura dos veces</li>
        </ul>
      </aside>
      <main className="login__panel" id="contenido">
        <form className="tarjeta login__formulario" onSubmit={enviar} noValidate aria-describedby="login-ayuda">
          <h1>Iniciar sesión</h1>
          <p id="login-ayuda" className="texto-tenue">
            Use su cuenta de NovaTech. La sesión dura 30 minutos y se cierra al recargar la página.
          </p>
          {aviso && !m && <Aviso tipo="advertencia" titulo={aviso} />}
          {m && (
            <Aviso ref={avisoRef} tipo="error" titulo={m.titulo}>
              {m.detalle && m.detalle !== m.titulo && <p>{m.detalle}</p>}
            </Aviso>
          )}
          <div className="campo">
            <label htmlFor="email">Correo electrónico</label>
            <input
              id="email"
              type="email"
              autoComplete="username"
              required
              autoFocus
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          </div>
          <div className="campo">
            <label htmlFor="password">Contraseña</label>
            <input
              id="password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </div>
          <button type="submit" className="boton boton--primario boton--bloque" disabled={enviando || !email.trim() || !password}>
            {enviando ? 'Verificando…' : 'Entrar'}
          </button>
        </form>
      </main>
    </div>
  );
}
