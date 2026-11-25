import { apiClient } from '../api/apiClient';
import {
  User,
  UserRole,
  UpcomingBirthday,
  UserCatalogs,
  DocumentType,
} from '../../models';

export interface CreateUserDto {
  nombre: string;
  apellido: string;
  correo: string;
  contrasena: string;
  rolNombre: UserRole;
  tipoDocumento?: DocumentType | string;
  numeroDocumento?: string | null;
  sedeId?: number | null;
  categoria?: string | null;
  preferenciaTema?: string;
  fechaNacimiento?: string | null;
}

export interface UpdateUserDto {
  nombre: string;
  apellido: string;
  correo: string;
  rolNombre: UserRole;
  tipoDocumento?: DocumentType | string;
  numeroDocumento?: string | null;
  sedeId?: number | null;
  /** Sin enviar conserva la que tiene; vacía la deja automática (por edad en CLUB, PRINCIPIANTE en ESCUELA). */
  categoria?: string | null;
  preferenciaTema?: string;
  fechaNacimiento?: string | null;
}

export const DEFAULT_USER_CATALOGS: UserCatalogs = {
  documentTypes: ['CC', 'TI'],
  modalities: [
    {
      id: 1,
      nombre: 'ESCUELA',
      categorias: ['PRINCIPIANTE', 'INTERMEDIO', 'AVANZADO'],
    },
    {
      id: 2,
      nombre: 'CLUB',
      categorias: ['PRECLUB', 'MENORES', 'TRANSICION', 'PREJUVENIL', 'JUVENIL', 'MAYORES'],
    },
  ],
  clubAgeRules: [
    { categoria: 'PRECLUB', rangoEdad: 'Menores de 7 años', edades: [4, 5, 6] },
    { categoria: 'MENORES', rangoEdad: '7 a 10 años', edades: [7, 8, 9, 10] },
    { categoria: 'TRANSICION', rangoEdad: '11 a 13 años', edades: [11, 12, 13] },
    { categoria: 'PREJUVENIL', rangoEdad: '14 años', edades: [14] },
    { categoria: 'JUVENIL', rangoEdad: '15 a 17 años', edades: [15, 16, 17] },
    { categoria: 'MAYORES', rangoEdad: '18 años en adelante (Única / Senior)', edades: [] },
  ],
};

export const userService = {
  getAllUsers: async (filters?: {
    modalidad?: string;
    categoria?: string;
    edad?: number;
  }): Promise<User[]> => {
    const params: Record<string, string | number> = {};
    if (filters?.modalidad && filters.modalidad !== 'ALL') params.modalidad = filters.modalidad;
    if (filters?.categoria && filters.categoria !== 'ALL') params.categoria = filters.categoria;
    if (filters?.edad !== undefined && filters.edad > 0) params.edad = filters.edad;

    const response = await apiClient.get<User[]>(
      '/api/users',
      Object.keys(params).length > 0 ? { params } : undefined
    );
    return response.data;
  },

  getCatalogs: async (): Promise<UserCatalogs> => {
    const response = await apiClient.get<UserCatalogs>('/api/users/catalogs');
    return response.data ?? DEFAULT_USER_CATALOGS;
  },

  getUpcomingBirthdays: async (withinDays = 366): Promise<UpcomingBirthday[]> => {
    const response = await apiClient.get<UpcomingBirthday[]>('/api/users/birthdays', {
      params: { withinDays },
    });
    return response.data;
  },

  createUser: async (data: CreateUserDto): Promise<User> => {
    const response = await apiClient.post<User>('/api/users', data);
    return response.data;
  },

  updateUser: async (id: number, data: UpdateUserDto): Promise<User> => {
    const response = await apiClient.put<User>(`/api/users/${id}`, data);
    return response.data;
  },

  promoteToClub: async (id: number, categoriaClub?: string): Promise<User> => {
    const response = await apiClient.post<User>(
      `/api/users/${id}/promote-to-club`,
      categoriaClub ? { categoriaClub } : {}
    );
    return response.data;
  },

  assignCategory: async (
    id: number,
    categoria: string,
    sedeId?: number | null
  ): Promise<User> => {
    const response = await apiClient.patch<User>(`/api/users/${id}/category`, {
      categoria,
      sedeId: sedeId ?? undefined,
    });
    return response.data;
  },

  updateUserStatus: async (id: number, activo: boolean): Promise<void> => {
    await apiClient.patch(`/api/users/${id}/status`, activo, {
      headers: {
        'Content-Type': 'application/json',
      },
    });
  },

  resetPassword: async (id: number): Promise<void> => {
    await apiClient.post(`/api/users/${id}/reset-password`);
  },

  deleteUser: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/users/${id}`);
  },
};
