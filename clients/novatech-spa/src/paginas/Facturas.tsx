import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { Vacio } from '../componentes/Estados';
import { formatoFechaHora, formatoMoneda } from '../formato';
import { useCarrito } from '../ventas/CarritoContext';

/**
 * La API de la Parte 3 no expone un listado de facturas (solo `GET /api/facturas/{id}`), así que esta
 * pantalla ofrece dos caminos: las facturas emitidas en esta sesión y abrir una por su identificador.
 * El listado completo, con filtros, sigue en el módulo de Facturación del sistema web.
 */
export function Facturas() {
  const { recientes } = useCarrito();
  const { tienePermiso } = useAuth();
  const navegar = useNavigate();
  const [numero, setNumero] = useState('');
  const [error, setError] = useState<string | null>(null);

  function abrir(e: FormEvent) {
    e.preventDefault();
    const id = Number(numero.trim());
    if (!Number.isInteger(id) || id <= 0) {
      setError('Escriba un número entero mayor que cero.');
      return;
    }
    setError(null);
    navegar(`/facturas/${id}`);
  }

  return (
    <section className="pagina" aria-labelledby="titulo-facturas">
      <header className="pagina__encabezado">
        <div>
          <h1 id="titulo-facturas">Facturas</h1>
          <p className="texto-tenue">Consulte el detalle, el e-NCF, el estado ante la DGII y descargue el PDF.</p>
        </div>
        {tienePermiso(PERMISOS.ventasCrear, PERMISOS.facturacionEmitir) && (
          <Link to="/ventas/nueva" className="boton boton--primario">
            Nueva venta
          </Link>
        )}
      </header>

      <div className="tarjeta">
        <form className="filtros" onSubmit={abrir} noValidate>
          <div className="campo">
            <label htmlFor="id-factura">Abrir factura por su identificador</label>
            <input
              id="id-factura"
              type="text"
              inputMode="numeric"
              value={numero}
              onChange={(e) => setNumero(e.target.value)}
              aria-invalid={error ? true : undefined}
              aria-describedby={error ? 'error-id-factura' : 'ayuda-id-factura'}
            />
            {error ? (
              <p id="error-id-factura" className="campo__error">
                {error}
              </p>
            ) : (
              <p id="ayuda-id-factura" className="campo__ayuda">
                Es el número que aparece en la dirección de la factura (no el e-NCF).
              </p>
            )}
          </div>
          <button type="submit" className="boton boton--secundario">
            Abrir
          </button>
        </form>
      </div>

      <div className="tarjeta">
        <h2 className="tarjeta__titulo">Emitidas en esta sesión</h2>
        {recientes.length === 0 ? (
          <Vacio titulo="Todavía no ha emitido facturas en esta sesión." />
        ) : (
          <div className="tabla-contenedor">
            <table className="tabla">
              <caption className="solo-lectores">Facturas emitidas en esta sesión</caption>
              <thead>
                <tr>
                  <th scope="col">Factura</th>
                  <th scope="col">e-NCF</th>
                  <th scope="col">Emitida</th>
                  <th scope="col" className="num">
                    Total
                  </th>
                </tr>
              </thead>
              <tbody>
                {recientes.map((r) => (
                  <tr key={r.facturaId}>
                    <td>
                      <Link to={`/facturas/${r.facturaId}`}>{r.numeroFactura}</Link>
                    </td>
                    <td className="mono">{r.encf ?? '—'}</td>
                    <td>{formatoFechaHora(r.emitidaEn)}</td>
                    <td className="num">{formatoMoneda(r.total)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </section>
  );
}
