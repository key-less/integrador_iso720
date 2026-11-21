import { forwardRef, type ReactNode } from 'react';
import { ApiError, mensajeDeError } from '../api/errores';

type TipoAviso = 'info' | 'exito' | 'advertencia' | 'error';

interface PropsAviso {
  tipo?: TipoAviso;
  titulo?: string;
  children?: ReactNode;
  acciones?: ReactNode;
}

/**
 * Aviso accesible. Los errores usan `role="alert"` (el lector de pantalla los anuncia de inmediato);
 * el resto, `role="status"` (se anuncian sin interrumpir). Acepta ref para mover el foco al aviso.
 */
export const Aviso = forwardRef<HTMLDivElement, PropsAviso>(function Aviso({ tipo = 'info', titulo, children, acciones }, ref) {
  return (
    <div ref={ref} tabIndex={-1} className={`aviso aviso--${tipo}`} role={tipo === 'error' ? 'alert' : 'status'}>
      <div className="aviso__cuerpo">
        {titulo && <p className="aviso__titulo">{titulo}</p>}
        {children && <div className="aviso__texto">{children}</div>}
      </div>
      {acciones && <div className="aviso__acciones">{acciones}</div>}
    </div>
  );
});

export function Cargando({ texto = 'Cargando…' }: { texto?: string }) {
  return (
    <div className="cargando" role="status" aria-live="polite">
      <span className="cargando__giro" aria-hidden="true" />
      <span>{texto}</span>
    </div>
  );
}

export function Vacio({ titulo, children }: { titulo: string; children?: ReactNode }) {
  return (
    <div className="vacio">
      <p className="vacio__titulo">{titulo}</p>
      {children && <div className="vacio__texto">{children}</div>}
    </div>
  );
}

/** Error de carga con botón para reintentar. Un 404 se muestra como "no existe", no como fallo. */
export function ErrorCarga({ error, alReintentar }: { error: unknown; alReintentar?: () => void }) {
  const noExiste = error instanceof ApiError && error.status === 404;
  const titulo = error instanceof ApiError ? error.explicacion : 'No se pudo cargar la información.';
  const detalle = mensajeDeError(error);
  return (
    <Aviso
      tipo={noExiste ? 'advertencia' : 'error'}
      titulo={titulo}
      acciones={
        alReintentar && !noExiste ? (
          <button type="button" className="boton boton--secundario" onClick={alReintentar}>
            Reintentar
          </button>
        ) : undefined
      }
    >
      {detalle !== titulo && <p>{detalle}</p>}
    </Aviso>
  );
}

export function DetalleError({ error }: { error: unknown }) {
  if (!(error instanceof ApiError)) return <p>{mensajeDeError(error)}</p>;
  const validacion = error.mensajesValidacion;
  return (
    <>
      {error.detalle && error.detalle !== error.explicacion && <p>{error.detalle}</p>}
      {validacion.length > 0 && (
        <ul className="aviso__lista">
          {validacion.map((m) => (
            <li key={m}>{m}</li>
          ))}
        </ul>
      )}
      {error.problema?.traceId && (
        <p className="texto-tenue">
          Referencia para soporte: <code>{error.problema.traceId}</code>
        </p>
      )}
    </>
  );
}
