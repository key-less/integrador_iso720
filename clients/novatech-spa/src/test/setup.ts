import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

// Sin `globals: true` Testing Library no desmonta solo entre pruebas: se hace aquí para que no se filtre estado.
afterEach(() => {
  cleanup();
});
