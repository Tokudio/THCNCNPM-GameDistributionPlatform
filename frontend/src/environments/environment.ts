export const environment: {
  readonly production: boolean;
  /**
   * Public origin of the GameVault Backend API (e.g. "https://api.gamevault.example.com").
   * Leave empty ("") for local development (proxy.conf.json) and same-origin hosting.
   */
  readonly apiBaseUrl: string;
} = {
  production: false,
  apiBaseUrl: '',
};

