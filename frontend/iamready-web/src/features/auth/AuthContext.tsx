import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { apiClient, onAuthExpired, refreshAccessTokenSingleFlight, setAccessToken } from '../../services/apiClient';
import type { AuthResponse, CurrentUser } from '../../types/api';

interface AuthContextValue {
  user: CurrentUser | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  login: (email: string, password: string) => Promise<CurrentUser>;
  registerStudent: (payload: {
    firstName: string;
    lastName: string;
    email: string;
    password: string;
    phoneNumber?: string;
    collegeDetails: string;
    academicYear: number;
    semester: number;
  }) => Promise<CurrentUser>;
  logout: () => Promise<void>;
  refreshUser: () => Promise<CurrentUser | null>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [isLoading, setIsLoading] = useState(true);

  const refreshUser = useCallback(async (): Promise<CurrentUser | null> => {
    try {
      const me = await apiClient.get<CurrentUser>('/auth/me');
      setUser(me.data);
      return me.data;
    } catch {
      setUser(null);
      return null;
    }
  }, []);

  useEffect(() => {
    const unsubscribe = onAuthExpired(() => {
      setAccessToken(null);
      setUser(null);
    });
    return unsubscribe;
  }, []);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const token = await refreshAccessTokenSingleFlight();
        if (!token) {
          if (active) setUser(null);
          return;
        }
        const me = await apiClient.get<CurrentUser>('/auth/me');
        if (active) setUser(me.data);
      } catch {
        setAccessToken(null);
        if (active) setUser(null);
      } finally {
        if (active) setIsLoading(false);
      }
    })();
    return () => {
      active = false;
    };
  }, []);

  const login = useCallback(async (email: string, password: string): Promise<CurrentUser> => {
    const res = await apiClient.post<AuthResponse>('/auth/login', { email, password });
    setAccessToken(res.data.accessToken);
    const me = await apiClient.get<CurrentUser>('/auth/me');
    setUser(me.data);
    return me.data;
  }, []);

  const registerStudent = useCallback(
    async (payload: {
      firstName: string;
      lastName: string;
      email: string;
      password: string;
      phoneNumber?: string;
      collegeDetails: string;
      academicYear: number;
      semester: number;
    }): Promise<CurrentUser> => {
      const res = await apiClient.post<AuthResponse>('/auth/register', payload);
      setAccessToken(res.data.accessToken);
      const me = await apiClient.get<CurrentUser>('/auth/me');
      setUser(me.data);
      return me.data;
    },
    [],
  );

  const logout = useCallback(async () => {
    try {
      await apiClient.post('/auth/logout');
    } finally {
      setAccessToken(null);
      setUser(null);
    }
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        isLoading,
        isAuthenticated: !!user,
        login,
        registerStudent,
        logout,
        refreshUser,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}
