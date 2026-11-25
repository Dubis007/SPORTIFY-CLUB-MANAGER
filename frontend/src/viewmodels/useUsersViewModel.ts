import { useState, useEffect, useCallback, useMemo } from 'react';
import {
  userService,
  CreateUserDto,
  UpdateUserDto,
} from '../services/users/userService';
import { locationService, LocationDto } from '../services/api/locationService';
import { useAuth } from '../context/AuthContext';
import { User, UserCatalogs, UserRole } from '../models';
import { getColombiaTodayIsoDate } from '../utils/colombiaTime';

const FALLBACK_USER_CATALOGS: UserCatalogs = {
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

export type UserRoleFilter = 'ALL' | UserRole;
export type UserStatusFilter = 'ALL' | 'ACTIVE' | 'INACTIVE';

export interface UserDirectoryCounters {
  totalUsuarios: number;
  usuariosActivos: number;
  usuariosInactivos: number;
  miembrosTotal: number;
  miembrosActivos: number;
  miembrosInactivos: number;
  entrenadores: number;
  contadores: number;
  administradores: number;
}

function escapeCsvCell(value: string | number | boolean | null | undefined): string {
  const raw = value === null || value === undefined ? '' : String(value);
  if (raw.includes(';') || raw.includes('"') || raw.includes('\n') || raw.includes('\r')) {
    return `"${raw.replace(/"/g, '""')}"`;
  }
  return raw;
}

/**
 * Construye contenido CSV codificado con BOM UTF-8 (\uFEFF) y delimitador ';'
 * para apertura directa en Microsoft Excel en español conservando tildes y eñes (VID1-RF-013).
 */
export function buildUsersExcelCsv(rows: User[], locationsMap?: Map<number, string>): string {
  const header = [
    'ID',
    'Nombre',
    'Apellido',
    'Correo Electrónico',
    'Rol',
    'Estado',
    'Sede',
    'Fecha Registro',
  ].join(';');

  const lines = rows.map((u) => {
    const sedeLabel =
      u.sedeNombre ||
      (u.sedeId && locationsMap?.get(u.sedeId)) ||
      'Sin sede asignada';
    const fechaLabel = u.creadoEn ? u.creadoEn.slice(0, 10) : '';

    return [
      escapeCsvCell(u.id),
      escapeCsvCell(u.nombre),
      escapeCsvCell(u.apellido),
      escapeCsvCell(u.correo),
      escapeCsvCell(u.rol),
      escapeCsvCell(u.activo ? 'Activo' : 'Inactivo'),
      escapeCsvCell(sedeLabel),
      escapeCsvCell(fechaLabel),
    ].join(';');
  });

  return `\uFEFF${[header, ...lines].join('\r\n')}`;
}

export const useUsersViewModel = () => {
  const { user: sessionUser } = useAuth();
  // Las sedes las administra solo el ADMIN (/api/locations responde 403 a los demás roles).
  // El contador reutiliza este directorio en Membresías y no las necesita.
  const canReadLocations = sessionUser?.rol === UserRole.ADMIN;

  const [users, setUsers] = useState<User[]>([]);
  const [locations, setLocations] = useState<LocationDto[]>([]);
  const [catalogs, setCatalogs] = useState<UserCatalogs>(FALLBACK_USER_CATALOGS);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  // Filtros combinables (Rol, Estado, Sede/Modalidad, Categoría y Edad exacta)
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [roleFilter, setRoleFilter] = useState<UserRoleFilter>('ALL');
  const [statusFilter, setStatusFilter] = useState<UserStatusFilter>('ALL');
  const [sedeFilter, setSedeFilter] = useState<string>('ALL');
  const [modalidadFilter, setModalidadFilter] = useState<string>('ALL');
  const [categoriaFilter, setCategoriaFilter] = useState<string>('ALL');
  const [edadFilter, setEdadFilter] = useState<string>('ALL');

  const fetchUsers = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const catalogsPromise =
        typeof userService.getCatalogs === 'function'
          ? Promise.resolve(userService.getCatalogs()).catch(() => FALLBACK_USER_CATALOGS)
          : Promise.resolve(FALLBACK_USER_CATALOGS);

      const [usersData, locationsData, catalogsData] = await Promise.all([
        userService.getAllUsers(),
        canReadLocations
          ? locationService.getAll().catch(() => [] as LocationDto[])
          : Promise.resolve([] as LocationDto[]),
        catalogsPromise,
      ]);

      const mappedData: User[] = usersData.map((u: any) => ({
        ...u,
        rol: u.roles && u.roles.length > 0 ? u.roles[0] : (u.rol || UserRole.MIEMBRO),
        modalidad: u.modalidad || (u.sedeId === 2 ? 'CLUB' : 'ESCUELA'),
      }));
      setUsers(mappedData);
      setLocations(locationsData);
      if (catalogsData) setCatalogs(catalogsData);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener usuarios');
    } finally {
      setLoading(false);
    }
  }, [canReadLocations]);

  const locationsMap = useMemo(() => {
    const map = new Map<number, string>();
    for (const loc of locations) {
      map.set(loc.id, loc.nombre);
    }
    return map;
  }, [locations]);

  const counters = useMemo<UserDirectoryCounters>(() => {
    let usuariosActivos = 0;
    let miembrosTotal = 0;
    let miembrosActivos = 0;
    let entrenadores = 0;
    let contadores = 0;
    let administradores = 0;

    for (const u of users) {
      if (u.activo) usuariosActivos += 1;

      if (u.rol === UserRole.MIEMBRO) {
        miembrosTotal += 1;
        if (u.activo) miembrosActivos += 1;
      } else if (u.rol === UserRole.ENTRENADOR) {
        entrenadores += 1;
      } else if (u.rol === UserRole.CONTADOR) {
        contadores += 1;
      } else if (u.rol === UserRole.ADMIN) {
        administradores += 1;
      }
    }

    return {
      totalUsuarios: users.length,
      usuariosActivos,
      usuariosInactivos: users.length - usuariosActivos,
      miembrosTotal,
      miembrosActivos,
      miembrosInactivos: miembrosTotal - miembrosActivos,
      entrenadores,
      contadores,
      administradores,
    };
  }, [users]);

  const filteredUsers = useMemo(() => {
    const normalizedQuery = searchQuery.trim().toLowerCase();

    return users.filter((u) => {
      if (roleFilter !== 'ALL' && u.rol !== roleFilter) {
        return false;
      }
      if (statusFilter === 'ACTIVE' && !u.activo) {
        return false;
      }
      if (statusFilter === 'INACTIVE' && u.activo) {
        return false;
      }
      if (sedeFilter === 'UNASSIGNED') {
        if (u.sedeId) return false;
      } else if (sedeFilter !== 'ALL') {
        if (String(u.sedeId ?? '') !== sedeFilter) return false;
      }
      if (modalidadFilter !== 'ALL') {
        const userMod = (u.modalidad || (u.sedeId === 2 ? 'CLUB' : 'ESCUELA')).toUpperCase();
        if (userMod !== modalidadFilter.toUpperCase()) return false;
      }
      if (categoriaFilter !== 'ALL') {
        if ((u.categoria || '').toUpperCase() !== categoriaFilter.toUpperCase()) return false;
      }
      if (edadFilter !== 'ALL') {
        if (String(u.edad ?? '') !== edadFilter) return false;
      }

      if (normalizedQuery) {
        const fullName = `${u.nombre} ${u.apellido}`.toLowerCase();
        const email = (u.correo || '').toLowerCase();
        const doc = `${u.tipoDocumento || ''} ${u.numeroDocumento || ''}`.toLowerCase();
        const cat = (u.categoria || '').toLowerCase();
        const sedeName = (
          u.sedeNombre ||
          (u.sedeId ? locationsMap.get(u.sedeId) : '') ||
          ''
        ).toLowerCase();
        if (
          !fullName.includes(normalizedQuery) &&
          !email.includes(normalizedQuery) &&
          !sedeName.includes(normalizedQuery) &&
          !doc.includes(normalizedQuery) &&
          !cat.includes(normalizedQuery)
        ) {
          return false;
        }
      }

      return true;
    });
  }, [
    users,
    searchQuery,
    roleFilter,
    statusFilter,
    sedeFilter,
    modalidadFilter,
    categoriaFilter,
    edadFilter,
    locationsMap,
  ]);

  const hasActiveFilters =
    searchQuery.trim() !== '' ||
    roleFilter !== 'ALL' ||
    statusFilter !== 'ALL' ||
    sedeFilter !== 'ALL' ||
    modalidadFilter !== 'ALL' ||
    categoriaFilter !== 'ALL' ||
    edadFilter !== 'ALL';

  const clearFilters = useCallback(() => {
    setSearchQuery('');
    setRoleFilter('ALL');
    setStatusFilter('ALL');
    setSedeFilter('ALL');
    setModalidadFilter('ALL');
    setCategoriaFilter('ALL');
    setEdadFilter('ALL');
  }, []);

  const exportFilteredToExcelCsv = useCallback(() => {
    const csvContent = buildUsersExcelCsv(filteredUsers, locationsMap);
    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    const dateStamp = getColombiaTodayIsoDate();
    link.href = url;
    link.setAttribute('download', `Directorio_Usuarios_Sportify_${dateStamp}.csv`);
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    window.URL.revokeObjectURL(url);
    return csvContent;
  }, [filteredUsers, locationsMap]);

  const createUser = async (data: CreateUserDto) => {
    try {
      setFormError(null);
      const res = await userService.createUser(data);
      const newUser: User = {
        ...res,
        rol: (res as any).roles?.[0] || res.rol || UserRole.MIEMBRO,
        sedeNombre: res.sedeNombre ?? (res.sedeId ? locationsMap.get(res.sedeId) ?? null : null),
      };
      setUsers((prev) => [...prev, newUser]);
      return true;
    } catch (err: any) {
      setFormError(err.response?.data?.message || 'Error al crear usuario');
      return false;
    }
  };

  const updateUser = async (id: number, data: UpdateUserDto) => {
    try {
      setFormError(null);
      const res = await userService.updateUser(id, data);
      const updatedUser: User = {
        ...res,
        rol: (res as any).roles?.[0] || res.rol || UserRole.MIEMBRO,
        sedeNombre: res.sedeNombre ?? (res.sedeId ? locationsMap.get(res.sedeId) ?? null : null),
      };
      setUsers((prev) => prev.map((u) => (u.id === id ? updatedUser : u)));
      return true;
    } catch (err: any) {
      setFormError(err.response?.data?.message || 'Error al actualizar usuario');
      return false;
    }
  };

  const promoteUserToClub = async (id: number, categoriaClub?: string) => {
    try {
      const res = await userService.promoteToClub(id, categoriaClub);
      const updatedUser: User = {
        ...res,
        rol: (res as any).roles?.[0] || res.rol || UserRole.MIEMBRO,
        modalidad: 'CLUB',
        sedeId: res.sedeId ?? 2,
      };
      setUsers((prev) => prev.map((u) => (u.id === id ? updatedUser : u)));
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No fue posible promover al deportista a CLUB.');
      return false;
    }
  };

  const assignUserCategory = async (id: number, categoria: string, sedeId?: number | null) => {
    try {
      setFormError(null);
      const res = await userService.assignCategory(id, categoria, sedeId);
      const updatedUser: User = {
        ...res,
        rol: (res as any).roles?.[0] || res.rol || UserRole.MIEMBRO,
      };
      setUsers((prev) => prev.map((u) => (u.id === id ? updatedUser : u)));
      return true;
    } catch (err: any) {
      setFormError(err.response?.data?.message || 'No fue posible cambiar la categoría del deportista.');
      return false;
    }
  };

  const toggleUserStatus = async (id: number, currentStatus: boolean) => {
    try {
      await userService.updateUserStatus(id, !currentStatus);
      setUsers((prev) => prev.map((u) => (u.id === id ? { ...u, activo: !currentStatus } : u)));
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al actualizar estado del usuario');
      return false;
    }
  };

  const resetPassword = async (id: number) => {
    try {
      await userService.resetPassword(id);
      setUsers((prev) =>
        prev.map((u) => (u.id === id ? { ...u, solicitaCambioClave: false } : u))
      );
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al restablecer la contraseña');
      return false;
    }
  };

  const deleteUser = async (id: number) => {
    try {
      await userService.deleteUser(id);
      setUsers((prev) => prev.filter((u) => u.id !== id));
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al eliminar el usuario');
      return false;
    }
  };

  useEffect(() => {
    fetchUsers();
  }, [fetchUsers]);

  return {
    users,
    filteredUsers,
    locations,
    locationsMap,
    catalogs,
    counters,
    loading,
    error,
    formError,
    clearFormError: () => setFormError(null),
    searchQuery,
    setSearchQuery,
    roleFilter,
    setRoleFilter,
    statusFilter,
    setStatusFilter,
    sedeFilter,
    setSedeFilter,
    modalidadFilter,
    setModalidadFilter,
    categoriaFilter,
    setCategoriaFilter,
    edadFilter,
    setEdadFilter,
    hasActiveFilters,
    clearFilters,
    exportFilteredToExcelCsv,
    fetchUsers,
    createUser,
    updateUser,
    promoteUserToClub,
    assignUserCategory,
    toggleUserStatus,
    resetPassword,
    deleteUser,
  };
};
