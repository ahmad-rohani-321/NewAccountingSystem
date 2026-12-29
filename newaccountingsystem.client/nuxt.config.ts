import fs from 'fs';
import path from 'path';
import child_process from 'child_process';
import { env } from 'process';
import { authPaths, sectionPaths } from './src/routes.js'

const baseFolder =
    env.APPDATA !== undefined && env.APPDATA !== ''
        ? `${env.APPDATA}/ASP.NET/https`
        : `${env.HOME}/.aspnet/https`;

const certificateName = "newaccountingsystem.client";
const certFilePath = path.join(baseFolder, `${certificateName}.pem`);
const keyFilePath = path.join(baseFolder, `${certificateName}.key`);

if (process.env.NODE_ENV !== "production" && !fs.existsSync(baseFolder)) {
    fs.mkdirSync(baseFolder, { recursive: true });
}

if (process.env.NODE_ENV !== "production" && (!fs.existsSync(certFilePath) || !fs.existsSync(keyFilePath))) {
    if (0 !== child_process.spawnSync('dotnet', [
        'dev-certs',
        'https',
        '--export-path',
        certFilePath,
        '--format',
        'Pem',
        '--no-password',
    ], { stdio: 'inherit', }).status) {
        throw new Error("Could not create certificate.");
    }
}

const target = env.ASPNETCORE_HTTPS_PORT ? `https://localhost:${env.ASPNETCORE_HTTPS_PORT}` :
    env.ASPNETCORE_URLS ? env.ASPNETCORE_URLS.split(';')[0] : 'https://localhost:7031';

export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  ssr: false,
  pages: true,
  // Rebuild named routes when the shared navigation map changes during development.
  watch: [path.resolve('src/routes.js')],
  hooks: {
    'pages:extend'(pages) {
      const index = pages.findIndex(page => page.path === '/')
      const file = pages[index]?.file ?? path.resolve('app/pages/index.vue')
      pages.splice(index < 0 ? pages.length : index, index < 0 ? 0 : 1, ...Object.entries({ ...authPaths, ...sectionPaths })
        .map(([name, path]) => ({ name, path, file })))
      pages.push({ name: 'unknown', path: '/:pathMatch(.*)*', file })
    },
  },
  modules: ['@nuxt/ui'],
  ui: { fonts: false },
  icon: {
    provider: 'none',
    clientBundle: {
      scan: { globInclude: ['src/**/*.vue', 'src/**/*.js'] },
      // Page icons are composed dynamically in WorkspaceShell and AdminPanel.
      icons: [
        'house', 'messages-square', 'contact-round', 'package', 'warehouse', 'boxes',
        'history', 'triangle-alert', 'book-open', 'tags', 'shopping-cart', 'shopping-bag',
        'receipt-text', 'shopping-basket', 'settings-2', 'coins', 'users',
        'database-backup', 'database-zap', 'archive-restore',
        'chart-column-increasing', 'chart-column', 'wallet', 'scale', 'clipboard-list', 'banknote', 'hand-coins', 'file-text',
      ].map(icon => 'lucide:' + icon)
    }
  },
  appConfig: { ui: { colors: { primary: 'teal', neutral: 'zinc' } } },
  css: ['~~/src/assets/main.css'],
  devtools: { enabled: false },
  telemetry: false,
  devServer: {
    port: Number(env.DEV_SERVER_PORT || 65091),
    https: { key: keyFilePath, cert: certFilePath }
  },
  nitro: {
    output: env.NODE_ENV === 'production' ? { publicDir: path.resolve('dist') } : {},
    devProxy: {
      '/api': { target: target + '/api', secure: false },
      '/weatherforecast': { target: target + '/weatherforecast', secure: false }
    }
  }
})


