import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { crearCliente } from '../api/endpoints';
import type { ClienteApi } from '../api/tipos';
import { PERMISOS, useAuth } from '../auth/AuthContext';
import { AvisoErrorAlta } from '../altas/AvisoErrorAlta';
import { Campo } from '../altas/Campo';
import {
  CLIENTE_VACIO,
  aSolicitudCliente,
  erroresDeApi,
  validarCliente,
  type Errores,
  type FormCliente,
} from '../altas/validacion';
import { Aviso } from '../componentes/Estados';
import { formatoMoneda } from '../formato';

const CAMPOS = Object.keys(CLIENTE_VACIO) as (keyof FormCliente)[];

const AYUDA_DOCUMENTO: Record<string, string> = {
  RNC: '9 dígitos, sin guiones. El cliente recibirá factura de crédito fiscal (E31).',
  Cedula: '11 dígitos, sin guiones. El cliente recibirá factura de consumo (E32).',
  Pasaporte: 'Hasta 20 caracteres. El cliente recibirá factura de consumo (E32).',
};

export function NuevoCliente() {
  const { http, tienePermiso } = useAuth();
  const [form, setForm] = useState<FormCliente>(CLIENTE_VACIO);
  const [errores, setErrores] = useState<Errores>({});
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [general, setGeneral] = useState<string[]>([]);
  const [creado, setCreado] = useState<ClienteApi | null>(null);
  const avisoRef = useRef<HTMLDivElement>(null);
  const puedeVender = tienePermiso(PERMISOS.ventasCrear, PERMISOS.facturacionEmitir);

  useEffect(() => {
    if (error || creado) avisoRef.current?.focus();
  }, [error, creado]);

  function cambiar<K extends keyof FormCliente>(campo: K, valor: FormCliente[K]) {
    setForm((f) => ({ ...f, [campo]: valor }));
    // El error de un campo se borra al corregirlo; los demás se mantienen hasta el próximo envío.
    setErrores(({ [campo]: _quitado, ...resto }) => resto);
  }

  async function enviar(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setCreado(null);
    const locales = validarCliente(form);
    setErrores(locales);
    if (Object.keys(locales).length > 0) {
      const primero = Object.keys(locales)[0];
      if (primero) document.getElementById(primero)?.focus();
      return;
    }

    setEnviando(true);
    try {
      const cliente = await crearCliente(http, aSolicitudCliente(form));
      setCreado(cliente);
      setForm(CLIENTE_VACIO);
    } catch (err) {
      const { porCampo, general: otros } = erroresDeApi(err, CAMPOS);
      setErrores(porCampo);
      setGeneral(otros);
      setError(err);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section className="pagina" aria-labelledby="titulo-nuevo-cliente">
      <header className="pagina__encabezado">
        <div>
          <h1 id="titulo-nuevo-cliente">Nuevo cliente</h1>
          <p className="texto-tenue">El documento y el email no pueden estar registrados en otro cliente, aunque esté inactivo.</p>
        </div>
      </header>

      {creado && (
        <Aviso
          ref={avisoRef}
          tipo="exito"
          titulo={`Cliente «${creado.nombre}» registrado.`}
          acciones={
            puedeVender ? (
              <Link className="boton boton--secundario" to="/ventas/nueva">
                Ir a nueva venta
              </Link>
            ) : undefined
          }
        >
          <p>
            {creado.tipoDocumento} {creado.numeroDocumento} · Crédito disponible {formatoMoneda(creado.creditoDisponible)} · Recibe
            comprobante {creado.tipoComprobante === 'CreditoFiscal' ? 'de crédito fiscal (E31)' : 'de consumo (E32)'}.
          </p>
        </Aviso>
      )}
      {error !== null && <AvisoErrorAlta ref={avisoRef} error={error} general={general} />}

      <form className="tarjeta formulario-alta" onSubmit={enviar} noValidate aria-busy={enviando}>
        <fieldset className="formulario-alta__grupo">
          <legend className="tarjeta__titulo">Identificación</legend>
          <div className="formulario-alta__fila">
            <Campo id="tipoDocumento" etiqueta="Tipo de documento" error={errores.tipoDocumento}>
              {(p) => (
                <select {...p} value={form.tipoDocumento} onChange={(e) => cambiar('tipoDocumento', e.target.value as FormCliente['tipoDocumento'])}>
                  <option value="">Elija…</option>
                  <option value="RNC">RNC</option>
                  <option value="Cedula">Cédula</option>
                  <option value="Pasaporte">Pasaporte</option>
                </select>
              )}
            </Campo>
            <Campo
              id="numeroDocumento"
              etiqueta="Número de documento"
              error={errores.numeroDocumento}
              ayuda={AYUDA_DOCUMENTO[form.tipoDocumento]}
            >
              {(p) => (
                <input
                  {...p}
                  type="text"
                  inputMode={form.tipoDocumento === 'Pasaporte' ? 'text' : 'numeric'}
                  autoComplete="off"
                  value={form.numeroDocumento}
                  onChange={(e) => cambiar('numeroDocumento', e.target.value)}
                />
              )}
            </Campo>
          </div>
          <div className="formulario-alta__fila">
            <Campo id="nombre" etiqueta="Nombre" error={errores.nombre}>
              {(p) => <input {...p} type="text" autoComplete="off" value={form.nombre} onChange={(e) => cambiar('nombre', e.target.value)} />}
            </Campo>
            <Campo id="razonSocial" etiqueta="Razón social" opcional error={errores.razonSocial}>
              {(p) => <input {...p} type="text" autoComplete="off" value={form.razonSocial} onChange={(e) => cambiar('razonSocial', e.target.value)} />}
            </Campo>
          </div>
        </fieldset>

        <fieldset className="formulario-alta__grupo">
          <legend className="tarjeta__titulo">Contacto</legend>
          <div className="formulario-alta__fila">
            <Campo id="email" etiqueta="Email" error={errores.email}>
              {(p) => <input {...p} type="email" autoComplete="off" value={form.email} onChange={(e) => cambiar('email', e.target.value)} />}
            </Campo>
            <Campo id="telefono" etiqueta="Teléfono" error={errores.telefono}>
              {(p) => <input {...p} type="tel" autoComplete="off" value={form.telefono} onChange={(e) => cambiar('telefono', e.target.value)} />}
            </Campo>
          </div>
          <Campo id="direccion" etiqueta="Dirección" opcional error={errores.direccion}>
            {(p) => <input {...p} type="text" autoComplete="off" value={form.direccion} onChange={(e) => cambiar('direccion', e.target.value)} />}
          </Campo>
        </fieldset>

        <fieldset className="formulario-alta__grupo">
          <legend className="tarjeta__titulo">Crédito</legend>
          <Campo
            id="limiteCredito"
            etiqueta="Límite de crédito (RD$)"
            error={errores.limiteCredito}
            ayuda="Con 0, el cliente solo compra de contado."
          >
            {(p) => (
              <input
                {...p}
                className="formulario-alta__monto"
                type="number"
                inputMode="decimal"
                min={0}
                step="0.01"
                value={form.limiteCredito}
                onChange={(e) => cambiar('limiteCredito', e.target.value)}
              />
            )}
          </Campo>
        </fieldset>

        <div className="formulario-alta__acciones">
          <button type="submit" className="boton boton--primario" disabled={enviando}>
            {enviando ? 'Registrando…' : 'Registrar cliente'}
          </button>
        </div>
      </form>
    </section>
  );
}
