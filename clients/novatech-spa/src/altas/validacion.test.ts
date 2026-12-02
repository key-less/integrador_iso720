import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/errores';
import {
  CLIENTE_VACIO,
  PRODUCTO_VACIO,
  aSolicitudCliente,
  aSolicitudProducto,
  erroresDeApi,
  validarCliente,
  validarProducto,
  type FormCliente,
  type FormProducto,
} from './validacion';

const clienteValido: FormCliente = {
  ...CLIENTE_VACIO,
  tipoDocumento: 'RNC',
  numeroDocumento: '131246753',
  nombre: 'Distribuidora Caribe',
  email: 'compras@caribe.com.do',
  telefono: '809-555-0110',
};

const productoValido: FormProducto = { ...PRODUCTO_VACIO, categoriaId: '3', sku: 'RAM-32', nombre: 'RAM 32 GB', precio: '8500', costo: '6200' };

describe('validarCliente', () => {
  it('acepta un cliente completo', () => {
    expect(validarCliente(clienteValido)).toEqual({});
  });

  it('exige los campos obligatorios', () => {
    expect(Object.keys(validarCliente(CLIENTE_VACIO)).sort()).toEqual(['email', 'nombre', 'numeroDocumento', 'telefono', 'tipoDocumento']);
  });

  it.each([
    ['RNC', '12345678', 'El RNC tiene 9 dígitos'],
    ['RNC', '131-24675-3', 'El RNC tiene 9 dígitos'],
    ['Cedula', '0012345678', 'La cédula tiene 11 dígitos'],
  ] as const)('%s %s no tiene el formato del documento', (tipo, documento, mensaje) => {
    expect(validarCliente({ ...clienteValido, tipoDocumento: tipo, numeroDocumento: documento }).numeroDocumento).toContain(mensaje);
  });

  it('rechaza email, teléfono y límite inválidos', () => {
    const e = validarCliente({ ...clienteValido, email: 'sin-arroba', telefono: 'abc', limiteCredito: '-1' });
    expect(Object.keys(e).sort()).toEqual(['email', 'limiteCredito', 'telefono']);
  });

  it('arma la solicitud sin espacios y omite los opcionales vacíos', () => {
    expect(aSolicitudCliente({ ...clienteValido, nombre: '  Caribe  ', razonSocial: '   ', limiteCredito: '2500.5' })).toEqual({
      tipoDocumento: 'RNC',
      numeroDocumento: '131246753',
      nombre: 'Caribe',
      razonSocial: undefined,
      email: 'compras@caribe.com.do',
      telefono: '809-555-0110',
      direccion: undefined,
      limiteCredito: 2500.5,
    });
  });
});

describe('validarProducto', () => {
  it('acepta un producto completo', () => {
    expect(validarProducto(productoValido)).toEqual({});
  });

  it('no deja un precio menor que el costo', () => {
    expect(validarProducto({ ...productoValido, precio: '100', costo: '200' }).precio).toBe('El precio de venta no puede ser menor que el costo.');
  });

  it('exige categoría, SKU, nombre, precio y costo, y un stock mínimo entero', () => {
    const e = validarProducto({ ...PRODUCTO_VACIO, stockMinimo: '1.5' });
    expect(Object.keys(e).sort()).toEqual(['categoriaId', 'costo', 'nombre', 'precio', 'sku', 'stockMinimo']);
  });

  it('arma la solicitud con números', () => {
    expect(aSolicitudProducto(productoValido)).toEqual({
      categoriaId: 3,
      sku: 'RAM-32',
      nombre: 'RAM 32 GB',
      descripcion: undefined,
      precio: 8500,
      costo: 6200,
      stockMinimo: 5,
    });
  });
});

describe('erroresDeApi', () => {
  it('asigna los errores del 400 a su campo sin importar mayúsculas y deja el resto como generales', () => {
    const error = new ApiError(400, { errors: { NumeroDocumento: ['RNC inválido'], email: ['Email inválido'], $: ['JSON roto'] } }, 'Revise');
    expect(erroresDeApi(error, ['numeroDocumento', 'email'])).toEqual({
      porCampo: { numeroDocumento: 'RNC inválido', email: 'Email inválido' },
      general: ['JSON roto'],
    });
  });
});
