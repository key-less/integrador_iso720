import { existsSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import basicSsl from '@vitejs/plugin-basic-ssl';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

/**
 * El cliente corre siempre en HTTPS (https://localhost:5173), porque la API solo acepta HTTPS y CORS
 * solo permite ese origen exacto.
 *
 * Hay dos maneras de obtener el certificado:
 * 1. Si existe `certs/localhost.pem` + `certs/localhost.key` (exportados con
 *    `dotnet dev-certs https --export-path ./certs/localhost.pem --format Pem --no-password`),
 *    se usa el certificado de desarrollo de .NET, que el sistema ya considera de confianza.
 * 2. Si no, `@vitejs/plugin-basic-ssl` genera uno autofirmado: el navegador pedirá aceptarlo la primera vez.
 */
const certificado = fileURLToPath(new URL('./certs/localhost.pem', import.meta.url));
const clave = fileURLToPath(new URL('./certs/localhost.key', import.meta.url));
const usarDevCerts = existsSync(certificado) && existsSync(clave);

export default defineConfig(({ mode }) => ({
  plugins: [react(), ...(usarDevCerts || mode === 'test' ? [] : [basicSsl()])],
  server: {
    port: 5173,
    // Si el puerto está ocupado es mejor fallar: CORS de la API solo permite :5173.
    strictPort: true,
    https: usarDevCerts ? { cert: readFileSync(certificado), key: readFileSync(clave) } : undefined,
  },
  preview: {
    port: 5173,
    strictPort: true,
  },
  test: {
    include: ['src/**/*.test.ts', 'src/**/*.test.tsx'],
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: false,
    restoreMocks: true,
  },
}));
