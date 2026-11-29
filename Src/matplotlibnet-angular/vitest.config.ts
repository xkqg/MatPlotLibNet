import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  resolve: {
    // The client package from its folder, as the React and Vue packages read it.
    alias: { '@matplotlibnet/client': fileURLToPath(new URL('../matplotlibnet-client/src/index.ts', import.meta.url)) },
  },
  test: {
    environment: 'node',
    globals: true,
  },
});
