import { ApiError } from '../api/errores';
import type { ClienteSolicitud, ProductoSolicitud, TipoDocumento } from '../api/tipos';

/**
 * Validación en el navegador de los formularios de alta. Repite las reglas de forma de la API (largos, obligatorios,
 * formato del documento) para avisar antes de enviar; la API vuelve a validar todo, incluidos el dígito verificador
 * del RNC o la cédula y los duplicados, que solo ella puede comprobar.
 */

export type Errores = Record<string, string>;

export interface FormCliente {
  tipoDocumento: TipoDocumento | '';
  numeroDocumento: string;
  nombre: string;
  razonSocial: string;
  email: string;
  telefono: string;
  direccion: string;
  limiteCredito: string;
}

export interface FormProducto {
  categoriaId: string;
  sku: string;
  nombre: string;
  descripcion: string;
  precio: string;
  costo: string;
  stockMinimo: string;
}

export const CLIENTE_VACIO: FormCliente = {
  tipoDocumento: '',
  numeroDocumento: '',
  nombre: '',
  razonSocial: '',
  email: '',
  telefono: '',
  direccion: '',
  limiteCredito: '0',
};

export const PRODUCTO_VACIO: FormProducto = {
  categoriaId: '',
  sku: '',
  nombre: '',
  descripcion: '',
  precio: '',
  costo: '',
  stockMinimo: '5',
};

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const TELEFONO = /^[0-9+()\-.\s]{7,20}$/;

function numero(texto: string): number {
  return texto.trim() === '' ? Number.NaN : Number(texto);
}

function largo(errores: Errores, campo: string, valor: string, maximo: number, etiqueta: string) {
  if (valor.trim().length > maximo) errores[campo] = `${etiqueta} no puede exceder los ${maximo} caracteres.`;
}

export function validarCliente(f: FormCliente): Errores {
  const e: Errores = {};
  const documento = f.numeroDocumento.trim();

  if (!f.tipoDocumento) e.tipoDocumento = 'Elija el tipo de documento.';
  if (!documento) e.numeroDocumento = 'El número de documento es obligatorio.';
  else if (f.tipoDocumento === 'RNC' && !/^\d{9}$/.test(documento)) e.numeroDocumento = 'El RNC tiene 9 dígitos, sin guiones.';
  else if (f.tipoDocumento === 'Cedula' && !/^\d{11}$/.test(documento)) e.numeroDocumento = 'La cédula tiene 11 dígitos, sin guiones.';
  else largo(e, 'numeroDocumento', documento, 20, 'El número de documento');

  if (!f.nombre.trim()) e.nombre = 'El nombre es obligatorio.';
  else largo(e, 'nombre', f.nombre, 150, 'El nombre');
  largo(e, 'razonSocial', f.razonSocial, 150, 'La razón social');

  if (!f.email.trim()) e.email = 'El email es obligatorio.';
  else if (!EMAIL.test(f.email.trim())) e.email = 'El email no tiene un formato válido.';

  if (!f.telefono.trim()) e.telefono = 'El teléfono es obligatorio.';
  else if (!TELEFONO.test(f.telefono.trim())) e.telefono = 'Escriba un teléfono válido, por ejemplo 809-555-0110.';

  largo(e, 'direccion', f.direccion, 250, 'La dirección');

  const limite = numero(f.limiteCredito);
  if (!Number.isFinite(limite) || limite < 0) e.limiteCredito = 'El límite de crédito debe ser 0 o mayor.';
  return e;
}

export function validarProducto(f: FormProducto): Errores {
  const e: Errores = {};
  if (!f.categoriaId) e.categoriaId = 'Elija una categoría.';

  if (!f.sku.trim()) e.sku = 'El SKU es obligatorio.';
  else largo(e, 'sku', f.sku, 30, 'El SKU');

  if (!f.nombre.trim()) e.nombre = 'El nombre es obligatorio.';
  else largo(e, 'nombre', f.nombre, 120, 'El nombre');
  largo(e, 'descripcion', f.descripcion, 500, 'La descripción');

  const precio = numero(f.precio);
  const costo = numero(f.costo);
  if (!Number.isFinite(precio) || precio <= 0) e.precio = 'El precio debe ser mayor que 0.';
  if (!Number.isFinite(costo) || costo <= 0) e.costo = 'El costo debe ser mayor que 0.';
  if (!e.precio && !e.costo && precio < costo) e.precio = 'El precio de venta no puede ser menor que el costo.';

  const minimo = numero(f.stockMinimo);
  if (!Number.isInteger(minimo) || minimo < 0) e.stockMinimo = 'El stock mínimo debe ser un número entero, 0 o mayor.';
  return e;
}

const opcional = (texto: string) => (texto.trim() ? texto.trim() : undefined);

export function aSolicitudCliente(f: FormCliente): ClienteSolicitud {
  return {
    tipoDocumento: f.tipoDocumento as TipoDocumento,
    numeroDocumento: f.numeroDocumento.trim(),
    nombre: f.nombre.trim(),
    razonSocial: opcional(f.razonSocial),
    email: f.email.trim(),
    telefono: f.telefono.trim(),
    direccion: opcional(f.direccion),
    limiteCredito: numero(f.limiteCredito),
  };
}

export function aSolicitudProducto(f: FormProducto): ProductoSolicitud {
  return {
    categoriaId: Number(f.categoriaId),
    sku: f.sku.trim(),
    nombre: f.nombre.trim(),
    descripcion: opcional(f.descripcion),
    precio: numero(f.precio),
    costo: numero(f.costo),
    stockMinimo: numero(f.stockMinimo),
  };
}

/**
 * Errores por campo de un 400 de la API. ASP.NET puede nombrar el campo como `NumeroDocumento` o `numeroDocumento`;
 * se compara sin mayúsculas contra los campos del formulario. Lo que no corresponde a ningún campo queda en `general`.
 */
export function erroresDeApi(error: unknown, campos: readonly string[]): { porCampo: Errores; general: string[] } {
  const porCampo: Errores = {};
  const general: string[] = [];
  if (!(error instanceof ApiError)) return { porCampo, general };
  for (const [clave, mensajes] of Object.entries(error.errores)) {
    const campo = campos.find((c) => c.toLowerCase() === clave.replace(/^\$\./, '').toLowerCase());
    if (campo && mensajes[0]) porCampo[campo] = mensajes[0];
    else general.push(...mensajes);
  }
  return { porCampo, general };
}
