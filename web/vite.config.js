import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { rolldown } from 'rolldown';
import { fileURLToPath } from 'node:url';

// Bundle directly: Vite's worker URL parsing truncates this checkout's C# path.
const backgroundWorker = {
  name: 'shopflow-background-worker',
  async buildStart() {
    const bundle = await rolldown({
      input: fileURLToPath(new URL('./src/lib/removeBackground.worker.js', import.meta.url)),
      platform: 'browser',
    });
    await bundle.write({ dir: fileURLToPath(new URL('./public/background-worker/', import.meta.url)), entryFileNames: 'remove.js', format: 'es', minify: true });
    await bundle.close();
  },
};

export default defineConfig({
  plugins: [backgroundWorker, react()],
  // The repository's C# path confuses Vite's HTML dependency scanner on Windows.
  optimizeDeps: { noDiscovery: true, include: ['react', 'react-dom/client', 'react/jsx-runtime', 'react/jsx-dev-runtime'] },
  server: { proxy: { '/api': { target: 'http://127.0.0.1:8080', changeOrigin: true }, '/images/products': { target: 'http://127.0.0.1:8080', changeOrigin: true } } },
  preview: { proxy: { '/api': { target: 'http://127.0.0.1:8080', changeOrigin: true }, '/images/products': { target: 'http://127.0.0.1:8080', changeOrigin: true } } },
});
