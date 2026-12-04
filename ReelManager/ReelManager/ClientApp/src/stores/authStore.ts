import { create } from 'zustand';
import { api } from '@/services/api';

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

export interface ToastItem {
  id: string;
  kind: 'success' | 'error' | 'info';
  message: string;
}

interface AppState {
  user: AuthUser | null;
  installed: boolean | null;
  loadingAuth: boolean;
  theme: 'light' | 'dark' | 'system';
  toasts: ToastItem[];
  checkBootstrap: () => Promise<void>;
  setUser: (u: AuthUser | null) => void;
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

const savedTheme = (localStorage.getItem('rm_theme') as 'light' | 'dark' | 'system') || 'light';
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
          set({ user: profile, loadingAuth: false });
        } catch {
          set({ user: null, loadingAuth: false });
        }
      } else {
        set({ user: null, loadingAuth: false });
      }
    } catch {
      set({ installed: false, user: null, loadingAuth: false });
    }
  },

  setUser: (user) => set({ user }),

  logout: async () => {
    try {
      await api.post('/api/auth/logout');
    } finally {
      set({ user: null });
    }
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
