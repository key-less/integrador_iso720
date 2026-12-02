import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { crearProducto, listarCategorias } from '../api/endpoints';
import { ApiError } from '../api/errores';
import type { ProductoApi } from '../api/tipos';
import { useAuth } from '../auth/AuthContext';
import { AvisoErrorAlta } from '../altas/AvisoErrorAlta';
import { Campo } from '../altas/Campo';
import {
  PRODUCTO_VACIO,
  aSolicitudProducto,
  erroresDeApi,
  validarProducto,
  type Errores,
  type FormProducto,
} from '../altas/validacion';
import { Aviso, Cargando, ErrorCarga, Vacio } from '../componentes/Estados';
import { formatoMoneda } from '../formato';
import { useCarga } from '../hooks';

const CAMPOS = Object.keys(PRODUCTO_VACIO) as (keyof FormProducto)[];

export function NuevoProducto() {
  const { http } = useAuth();
  const categorias = useCarga((signal) => listarCategorias(http, signal), [http]);
  const [form, setForm] = useState<FormProducto>(PRODUCTO_VACIO);
  const [errores, setErrores] = useState<Errores>({});
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [general, setGeneral] = useState<string[]>([]);
  const [creado, setCreado] = useState<ProductoApi | null>(null);
  const avisoRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (error || creado) avisoRef.current?.focus();
  }, [error, creado]);

  function cambiar<K extends keyof FormProducto>(campo: K, valor: FormProducto[K]) {
    setForm((f) => ({ ...f, [campo]: valor }));
    setErrores(({ [campo]: _quitado, ...resto }) => resto);
  }

  async function enviar(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setCreado(null);
    const locales = validarProducto(form);
    setErrores(locales);
    if (Object.keys(locales).length > 0) {
      const primero = Object.keys(locales)[0];
      if (primero) document.getElementById(primero)?.focus();
      return;
    }

    setEnviando(true);
    try {
      const producto = await crearProducto(http, aSolicitudProducto(form));
      setCreado(producto);
      // Se conserva la categoría: lo normal es registrar varios productos de la misma.
      setForm({ ...PRODUCTO_VACIO, categoriaId: form.categoriaId });
    } catch (err) {
      const { porCampo, general: otros } = erroresDeApi(err, CAMPOS);
      setErrores(porCampo);
      setGeneral(otros);
      setError(err);
      // La categoría pudo desactivarse mientras se llenaba el formulario: se vuelve a cargar la lista.
      if (err instanceof ApiError && err.codigo === 'CategoriaNoDisponible') {
        setErrores((actuales) => ({ ...actuales, categoriaId: 'Esta categoría ya no está disponible.' }));
        categorias.recargar();
      }
    } finally {
      setEnviando(false);
    }
  }

  const margen = Number(form.precio) - Number(form.costo);

  return (
    <section className="pagina" aria-labelledby="titulo-nuevo-producto">
      <header className="pagina__encabezado">
        <div>
          <p className="migas">
            <Link to="/catalogo">Catálogo</Link> / Nuevo producto
          </p>
          <h1 id="titulo-nuevo-producto">Nuevo producto</h1>
          <p className="texto-tenue">El producto se crea con existencia 0; el stock se carga con una entrada de inventario en la aplicación web.</p>
        </div>
      </header>

      {creado && (
        <Aviso
          ref={avisoRef}
          tipo="exito"
          titulo={`Producto «${creado.nombre}» registrado.`}
          acciones={
            <Link className="boton boton--secundario" to={`/productos/${creado.id}`}>
              Ver producto
            </Link>
          }
        >
          <p>
            SKU {creado.sku} · {creado.categoria} · Precio {formatoMoneda(creado.precio)}
          </p>
        </Aviso>
      )}
      {error !== null && <AvisoErrorAlta ref={avisoRef} error={error} general={general} />}

      {categorias.fase === 'cargando' && !categorias.datos && <Cargando texto="Cargando categorías…" />}
      {categorias.fase === 'error' && !categorias.datos && <ErrorCarga error={categorias.error} alReintentar={categorias.recargar} />}
      {categorias.datos && categorias.datos.length === 0 && (
        <Vacio titulo="No hay categorías activas.">Cree o active una categoría en la aplicación web antes de registrar productos.</Vacio>
      )}

      {categorias.datos && categorias.datos.length > 0 && (
        <form className="tarjeta formulario-alta" onSubmit={enviar} noValidate aria-busy={enviando}>
          <fieldset className="formulario-alta__grupo">
            <legend className="tarjeta__titulo">Datos del producto</legend>
            <div className="formulario-alta__fila">
              <Campo id="categoriaId" etiqueta="Categoría" error={errores.categoriaId}>
                {(p) => (
                  <select {...p} value={form.categoriaId} onChange={(e) => cambiar('categoriaId', e.target.value)}>
                    <option value="">Elija…</option>
                    {categorias.datos!.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.nombre}
                      </option>
                    ))}
                  </select>
                )}
              </Campo>
              <Campo id="sku" etiqueta="SKU" error={errores.sku} ayuda="Código único; no se puede cambiar después.">
                {(p) => <input {...p} type="text" autoComplete="off" value={form.sku} onChange={(e) => cambiar('sku', e.target.value.toUpperCase())} />}
              </Campo>
            </div>
            <Campo id="nombre" etiqueta="Nombre" error={errores.nombre}>
              {(p) => <input {...p} type="text" autoComplete="off" value={form.nombre} onChange={(e) => cambiar('nombre', e.target.value)} />}
            </Campo>
            <Campo id="descripcion" etiqueta="Descripción" opcional error={errores.descripcion}>
              {(p) => (
                <textarea {...p} rows={3} value={form.descripcion} onChange={(e) => cambiar('descripcion', e.target.value)} />
              )}
            </Campo>
          </fieldset>

          <fieldset className="formulario-alta__grupo">
            <legend className="tarjeta__titulo">Precio y existencia</legend>
            <div className="formulario-alta__fila formulario-alta__fila--tres">
              <Campo id="precio" etiqueta="Precio de venta (RD$)" error={errores.precio} ayuda="Sin ITBIS.">
                {(p) => (
                  <input {...p} className="formulario-alta__monto" type="number" inputMode="decimal" min={0} step="0.01" value={form.precio} onChange={(e) => cambiar('precio', e.target.value)} />
                )}
              </Campo>
              <Campo id="costo" etiqueta="Costo unitario (RD$)" error={errores.costo} ayuda="Dato interno: la API no lo muestra.">
                {(p) => (
                  <input {...p} className="formulario-alta__monto" type="number" inputMode="decimal" min={0} step="0.01" value={form.costo} onChange={(e) => cambiar('costo', e.target.value)} />
                )}
              </Campo>
              <Campo id="stockMinimo" etiqueta="Stock mínimo" error={errores.stockMinimo} ayuda="Por debajo, se marca «Bajo mínimo».">
                {(p) => (
                  <input {...p} className="formulario-alta__monto" type="number" inputMode="numeric" min={0} step="1" value={form.stockMinimo} onChange={(e) => cambiar('stockMinimo', e.target.value)} />
                )}
              </Campo>
            </div>
            {Number.isFinite(margen) && form.precio && form.costo && margen >= 0 && (
              <p className="campo__ayuda">Margen por unidad: {formatoMoneda(margen)}.</p>
            )}
          </fieldset>

          <div className="formulario-alta__acciones">
            <button type="submit" className="boton boton--primario" disabled={enviando}>
              {enviando ? 'Registrando…' : 'Registrar producto'}
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
