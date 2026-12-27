import { create } from 'zustand';
import { api, ApiError } from '@/services/api';
import { setLanguage, type Language } from '@/locales/i18n';

export interface AuthUser {
  id: number;
  username: string;
  email: string;
  firstName: string;
  lastName: string;
  mfaEnabled: boolean;
  mustChangePassword: boolean;
  language: string;
  theme: string;
  roles: string[];
  permissions: string[];
}

interface ToastItem {
  id: string;
  kind: 'success' | 'error' | 'info';
  message: string;
}

type Theme = 'light' | 'dark' | 'system';

interface AppState {
  user: AuthUser | null;
  installed: boolean | null;
  loadingAuth: boolean;
  theme: 'light' | 'dark' | 'system';
  toasts: ToastItem[];
  checkBootstrap: () => Promise<void>;
  setUser: (u: AuthUser | null) => void;
  savePreferences: (language: Language, theme: Theme) => Promise<void>;
  logout: () => Promise<void>;
  can: (permission: string) => boolean;
  setTheme: (theme: 'light' | 'dark' | 'system') => void;
  pushToast: (kind: ToastItem['kind'], message: string) => void;
  removeToast: (id: string) => void;
}

function applyThemeToDom(theme: 'light' | 'dark' | 'system') {
  const resolved = theme === 'system'
    ? (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')
    : theme;
  document.documentElement.setAttribute('data-theme', resolved);
}

window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => {
  if (useAppStore.getState().theme === 'system') applyThemeToDom('system');
});

const savedTheme = (localStorage.getItem('rm_theme') as 'light' | 'dark' | 'system') || 'system';
applyThemeToDom(savedTheme);

export const useAppStore = create<AppState>((set, get) => ({
  user: null,
  installed: null,
  loadingAuth: true,
  theme: savedTheme,
  toasts: [],

  checkBootstrap: async () => {
    set({ loadingAuth: true });
    try {
      const status = await api.get<{ isInstalled: boolean }>('/api/installer/status');
      set({ installed: status.isInstalled });
      if (status.isInstalled) {
        try {
          const profile = await api.get<AuthUser>('/api/account/profile');
          get().setUser(profile);
          set({ loadingAuth: false });
        } catch {
          set({ user: null, loadingAuth: false });
        }
      } else {
        set({ user: null, loadingAuth: false });
      }
    } catch {
      set({ installed: null, user: null, loadingAuth: false });
    }
  },

  // The account carries language and theme, so they follow the user to another device.
  setUser: (user) => {
    if (user) {
      if (user.language === 'en' || user.language === 'tr') setLanguage(user.language);
      if (user.theme === 'light' || user.theme === 'dark' || user.theme === 'system') get().setTheme(user.theme);
    }
    set({ user });
  },

  savePreferences: async (language, theme) => {
    setLanguage(language);
    get().setTheme(theme);
    const user = get().user;
    if (!user) return;
    await api.put('/api/account/profile', { firstName: user.firstName, lastName: user.lastName, language, theme });
    set({ user: { ...user, language, theme } });
  },

  logout: async () => {
    // Only a confirmed sign-out clears the page. An unreachable server would leave the session cookie active.
    try { await api.post('/api/auth/logout'); }
    catch (error) { if (!(error instanceof ApiError && error.status === 401)) throw error; }
    set({ user: null });
  },

  can: (permission) => {
    const user = get().user;
    if (!user) return false;
    if (user.roles.includes('SuperAdmin')) return true;
    return user.permissions.includes(permission) || user.permissions.includes('*');
  },

  setTheme: (theme) => {
    localStorage.setItem('rm_theme', theme);
    applyThemeToDom(theme);
    set({ theme });
  },

  pushToast: (kind, message) => {
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
    set((s) => ({ toasts: [...s.toasts, { id, kind, message }] }));
    setTimeout(() => get().removeToast(id), kind === 'error' ? 7000 : 4000);
  },

  removeToast: (id) => set((s) => ({ toasts: s.toasts.filter((t) => t.id !== id) }))
}));
