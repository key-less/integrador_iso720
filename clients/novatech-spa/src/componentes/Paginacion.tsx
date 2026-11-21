interface Props {
  pagina: number;
  totalPaginas: number;
  totalRegistros: number;
  alCambiar(pagina: number): void;
  deshabilitado?: boolean;
}

export function Paginacion({ pagina, totalPaginas, totalRegistros, alCambiar, deshabilitado }: Props) {
  if (totalPaginas <= 1) {
    return (
      <p className="paginacion__resumen" aria-live="polite">
        {totalRegistros} {totalRegistros === 1 ? 'registro' : 'registros'}
      </p>
    );
  }
  return (
    <nav className="paginacion" aria-label="Paginación">
      <button type="button" className="boton boton--secundario" onClick={() => alCambiar(pagina - 1)} disabled={deshabilitado || pagina <= 1}>
        ‹ Anterior
      </button>
      <span className="paginacion__resumen" aria-live="polite">
        Página {pagina} de {totalPaginas} · {totalRegistros} registros
      </span>
      <button
        type="button"
        className="boton boton--secundario"
        onClick={() => alCambiar(pagina + 1)}
        disabled={deshabilitado || pagina >= totalPaginas}
      >
        Siguiente ›
      </button>
    </nav>
  );
}
