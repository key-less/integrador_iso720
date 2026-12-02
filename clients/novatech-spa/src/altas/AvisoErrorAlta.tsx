import { forwardRef } from 'react';
import { ApiError, ErrorRed } from '../api/errores';
import { Aviso, DetalleError } from '../componentes/Estados';

interface Props {
  error: unknown;
  /** Mensajes de un 400 que no corresponden a ningún campo del formulario. */
  general: string[];
}

/**
 * Error del alta de un cliente o un producto. Un 400 ya marca cada campo, así que aquí solo se resume.
 * Si no hubo respuesta, el resultado es incierto: reintentar es seguro porque la API rechaza el registro repetido (409).
 */
export const AvisoErrorAlta = forwardRef<HTMLDivElement, Props>(function AvisoErrorAlta({ error, general }, ref) {
  if (error instanceof ErrorRed) {
    return (
      <Aviso ref={ref} tipo="advertencia" titulo="No se sabe si el registro se guardó.">
        <p>{error.message}</p>
        <p>Puede volver a enviarlo: si ya se había guardado, la API avisará que está repetido y no creará otro.</p>
      </Aviso>
    );
  }
  if (error instanceof ApiError && error.status === 400) {
    return (
      <Aviso ref={ref} tipo="error" titulo="Revise los campos marcados.">
        {general.length > 0 && (
          <ul className="aviso__lista">
            {general.map((m) => (
              <li key={m}>{m}</li>
            ))}
          </ul>
        )}
      </Aviso>
    );
  }
  return (
    <Aviso ref={ref} tipo="error" titulo={error instanceof ApiError ? error.explicacion : 'No se pudo registrar.'}>
      <DetalleError error={error} />
    </Aviso>
  );
});
