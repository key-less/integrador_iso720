import type { ReactNode } from 'react';

export interface PropsControl {
  id: string;
  'aria-invalid'?: true;
  'aria-describedby'?: string;
}

interface Props {
  id: string;
  etiqueta: string;
  error?: string;
  ayuda?: string;
  opcional?: boolean;
  /** Recibe los atributos que conectan el control con su etiqueta, su ayuda y su error. */
  children: (control: PropsControl) => ReactNode;
}

/** Campo de formulario accesible: el lector de pantalla anuncia la ayuda y el error junto con el control. */
export function Campo({ id, etiqueta, error, ayuda, opcional = false, children }: Props) {
  const idAyuda = ayuda ? `${id}-ayuda` : undefined;
  const idError = error ? `${id}-error` : undefined;
  const describe = [idError, idAyuda].filter(Boolean).join(' ') || undefined;

  return (
    <div className="campo">
      <label htmlFor={id}>
        {etiqueta}
        {opcional && <span className="campo__opcional"> (opcional)</span>}
      </label>
      {children({ id, 'aria-invalid': error ? true : undefined, 'aria-describedby': describe })}
      {error && (
        <p id={idError} className="campo__error">
          {error}
        </p>
      )}
      {ayuda && (
        <p id={idAyuda} className="campo__ayuda">
          {ayuda}
        </p>
      )}
    </div>
  );
}
