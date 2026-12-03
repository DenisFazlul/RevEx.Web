export const desktopApiUrl = import.meta.env.VITE_DESKTOP_API_URL || import.meta.env.VITE_API_URL || 'http://localhost:8082/'
export const helpUrl = import.meta.env.VITE_HELP_URL as string | undefined
const keycloakBase = (import.meta.env.VITE_KEYCLOAK_BASE_URL || 'http://localhost:8081').replace(/\/$/, '')
export const keycloakAdminUrl = import.meta.env.VITE_KEYCLOAK_URL || `${keycloakBase}/admin/master/console/`
export const keycloakRealmUrl = `${keycloakAdminUrl.replace(/\/$/, '').split('#')[0]}/#/revex`
