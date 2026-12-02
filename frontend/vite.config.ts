import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// https://vitejs.dev/config/
export default defineConfig({
  plugins: [vue()],

  // ─────────────────────────────────────────────────────────────────────────
  // Cross-Browser Compatibility Build Target (Modern Web Guidance)
  // Transpiles JS/TS output to be compatible with:
  //   Chrome 87+, Firefox 78+, Edge 88+, Safari 14+, Opera 73+, iOS 14+
  // ─────────────────────────────────────────────────────────────────────────
  build: {
    target: ['es2020', 'chrome87', 'firefox78', 'edge88', 'safari14'],
    cssTarget: ['chrome87', 'firefox78', 'edge88', 'safari14'],
    // Split vendor chunks for better caching across browsers
    rollupOptions: {
      output: {
        manualChunks: {
          'vendor-vue': ['vue', 'vue-router'],
          'vendor-http': ['axios'],
        },
      },
    },
  },

  // ─────────────────────────────────────────────────────────────────────────
  // CSS Processing: PostCSS + Autoprefixer
  // Automatically injects -webkit-, -moz-, -ms- vendor prefixes
  // ─────────────────────────────────────────────────────────────────────────
  css: {
    postcss: './postcss.config.cjs',
  },

  server: {
    host: '0.0.0.0',
    port: 6030,
    strictPort: true,
    watch: {
      usePolling: true,
    },
    proxy: {
      '/api': {
        target: process.env.VITE_BACKEND_URL || 'http://backend:8080',
        changeOrigin: true,
        secure: false,
      },
      '/hubs': {
        target: process.env.VITE_BACKEND_URL || 'http://backend:8080',
        changeOrigin: true,
        ws: true,
        secure: false,
      },
      '/swagger': {
        target: process.env.VITE_BACKEND_URL || 'http://backend:8080',
        changeOrigin: true,
        secure: false,
      },
    },
  },
})
