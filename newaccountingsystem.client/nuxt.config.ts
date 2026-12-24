import fs from 'fs';
import path from 'path';
import child_process from 'child_process';
import { env } from 'process';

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
  modules: ['@nuxt/ui'],
  ui: { fonts: false },
  icon: {
    provider: 'none',
    clientBundle: {
      scan: { globInclude: ['src/**/*.vue', 'src/**/*.js'] },
      icons: ['house', 'receipt-text', 'shopping-cart', 'book-open', 'package', 'boxes',
        'warehouse', 'contact-round', 'history', 'users', 'settings-2'].map(icon => 'lucide:' + icon)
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


