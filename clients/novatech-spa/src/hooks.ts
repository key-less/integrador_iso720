import { useCallback, useEffect, useRef, useState, type DependencyList } from 'react';

/** Retrasa un valor (p. ej. lo que se escribe en un buscador) para no llamar a la API en cada tecla. */
export function useRetardo<T>(valor: T, ms = 300): T {
  const [retrasado, setRetrasado] = useState(valor);
  useEffect(() => {
    const t = setTimeout(() => setRetrasado(valor), ms);
    return () => clearTimeout(t);
  }, [valor, ms]);
  return retrasado;
}

export type EstadoCarga<T> =
  | { fase: 'cargando'; datos: T | null; error: null }
  | { fase: 'listo'; datos: T; error: null }
  | { fase: 'error'; datos: T | null; error: unknown };

/**
 * Carga datos de la API cuando cambian las dependencias. Cancela la solicitud anterior (AbortController)
 * para que una respuesta lenta no pise a una más reciente, y expone `recargar` para el botón "Reintentar".
 */
export function useCarga<T>(cargar: (signal: AbortSignal) => Promise<T>, deps: DependencyList): EstadoCarga<T> & { recargar(): void } {
  const [estado, setEstado] = useState<EstadoCarga<T>>({ fase: 'cargando', datos: null, error: null });
  const [version, setVersion] = useState(0);
  const cargarRef = useRef(cargar);
  cargarRef.current = cargar;

  useEffect(() => {
    const control = new AbortController();
    setEstado((previo) => ({ fase: 'cargando', datos: previo.datos, error: null }));
    cargarRef
      .current(control.signal)
      .then((datos) => {
        if (!control.signal.aborted) setEstado({ fase: 'listo', datos, error: null });
      })
      .catch((error: unknown) => {
        if (!control.signal.aborted) setEstado((previo) => ({ fase: 'error', datos: previo.datos, error }));
      });
    return () => control.abort();
    // Las dependencias las define quien llama (como en useEffect); `cargar` se lee de la ref para no reiniciar en cada render.
  }, [...deps, version]);

  const recargar = useCallback(() => setVersion((v) => v + 1), []);
  return { ...estado, recargar };
}
