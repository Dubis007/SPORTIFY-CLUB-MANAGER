import React, { useEffect, useId, useRef, useState } from 'react';
import TableRegion from '../../components/common/TableRegion';
import toast from 'react-hot-toast';
import {
  Plus,
  Edit,
  Shield,
  Check,
  X,
  UserX,
  UserCheck,
  Key,
  Trash2,
  Users,
  Trophy,
  Dumbbell,
  Calculator,
  FileSpreadsheet,
  Search,
  FilterX,
  MapPin,
  Cake,
  HeartPulse,
  ArrowUpRight,
  Tags,
  AlertTriangle,
} from 'lucide-react';
import {
  useUsersViewModel,
  UserRoleFilter,
  UserStatusFilter,
} from '../../viewmodels/useUsersViewModel';
import { User, UserRole } from '../../models';
import { CreateUserDto, UpdateUserDto } from '../../services/users/userService';
import { useAuth } from '../../context/AuthContext';
import ConfirmDialogModal, {
  useConfirmDialog,
} from '../../components/common/ConfirmDialogModal';
import FormError from '../../components/common/FormError';
import MedicalRecordModal from '../../components/medical/MedicalRecordModal';
import { DOCUMENT_NUMBER_HINT, documentNumberInputProps } from '../../utils/documentNumber';
import { birthDateInputProps } from '../../utils/birthDate';
import { PASSWORD_HINT, newPasswordInputProps } from '../../utils/password';
import { markAutofocus } from '../../utils/dialogAutofocus';

const ESCUELA_CATEGORIES = ['PRINCIPIANTE', 'INTERMEDIO', 'AVANZADO'];
const CLUB_CATEGORIES = ['PRECLUB', 'MENORES', 'TRANSICION', 'PREJUVENIL', 'JUVENIL', 'MAYORES'];
/** En CLUB la categoría sale de la edad, salvo que se elija una. */
const AUTOMATIC_CATEGORY = '';
const EXACT_AGES = [5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18];

export default function UsersPage() {
  const captionId = useId();
  const { user: sessionUser } = useAuth();
  const isAdmin = !sessionUser || sessionUser.rol === UserRole.ADMIN;
  const isCoach = sessionUser?.rol === UserRole.ENTRENADOR;
  const canManageCategories = isAdmin || isCoach;

  const {
    filteredUsers,
    locations,
    locationsMap,
    counters,
    loading,
    error,
    formError,
    clearFormError,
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
  } = useUsersViewModel();

  const [isModalOpen, setIsModalOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingUser, setEditingUser] = useState<User | null>(null);
  const [medicalModalUser, setMedicalModalUser] = useState<User | null>(null);
  const [categoryModalUser, setCategoryModalUser] = useState<User | null>(null);
  const [selectedCategory, setSelectedCategory] = useState<string>('MENORES');
  const [selectedModalitySedeId, setSelectedModalitySedeId] = useState<string>('2');

  // Reasignar categoría: <dialog> nativo con showModal() (foco atrapado, Esc, inerte el resto de la página)
  const categoryDialogRef = useRef<HTMLDialogElement>(null);
  const userModalTitleId = useId();
  const userDialogRef = useRef<HTMLDialogElement>(null);
  const isCategoryOpen = categoryModalUser !== null;
  useEffect(() => {
    const dialog = categoryDialogRef.current;
    if (!dialog) return;

    if (isCategoryOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isCategoryOpen && dialog.open) {
      dialog.close();
    }
  }, [isCategoryOpen]);

  useEffect(() => {
    const dialog = userDialogRef.current;
    if (!dialog) return;

    if (isModalOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isModalOpen && dialog.open) {
      dialog.close();
    }
  }, [isModalOpen]);

  const closeCategoryDialog = () => categoryDialogRef.current?.close();

  const [initialCategory, setInitialCategory] = useState('');
  const [formData, setFormData] = useState({
    nombre: '',
    apellido: '',
    correo: '',
    contrasena: '',
    tipoDocumento: 'CC',
    numeroDocumento: '',
    rolNombre: UserRole.MIEMBRO as UserRole,
    sedeId: '1' as string,
    categoria: 'PRINCIPIANTE' as string,
    fechaNacimiento: '' as string,
  });

  // Misma regla que SportifyCategoryRules.ResolveModalityFromSede: el nombre de la sede y, si no lo dice, la 2 es CLUB
  const isClubSede = (sedeId: string) => {
    const nombre = (locationsMap.get(Number(sedeId)) ?? '').toUpperCase();
    if (nombre.includes('CLUB')) return true;
    if (nombre.includes('ESCUELA')) return false;
    return sedeId === '2';
  };

  const defaultCategory = (sedeId: string) => (isClubSede(sedeId) ? AUTOMATIC_CATEGORY : 'PRINCIPIANTE');

  const handleOpenModal = (user?: User) => {
    clearFormError();
    if (user) {
      const sedeId = user.sedeId ? String(user.sedeId) : '1';
      const categoria =
        user.categoria && (user.categoriaAsignadaManualmente || !isClubSede(sedeId))
          ? user.categoria
          : defaultCategory(sedeId);
      setEditingUser(user);
      setInitialCategory(categoria);
      setFormData({
        nombre: user.nombre,
        apellido: user.apellido,
        correo: user.correo,
        contrasena: '',
        tipoDocumento: user.tipoDocumento === 'TI' ? 'TI' : 'CC',
        numeroDocumento: user.numeroDocumento || '',
        rolNombre: user.rol,
        sedeId,
        categoria,
        fechaNacimiento: user.fechaNacimiento ? user.fechaNacimiento.slice(0, 10) : '',
      });
    } else {
      setEditingUser(null);
      setFormData({
        nombre: '',
        apellido: '',
        correo: '',
        contrasena: '',
        tipoDocumento: 'CC',
        numeroDocumento: '',
        rolNombre: UserRole.MIEMBRO,
        sedeId: '1',
        categoria: 'PRINCIPIANTE',
        fechaNacimiento: '',
      });
    }
    setIsModalOpen(true);
  };

  const { requestConfirm, confirmDialogProps } = useConfirmDialog();

  const handleStatusToggle = (user: User) => {
    const currentStatus = user.activo;
    requestConfirm({
      title: currentStatus ? 'Desactivar usuario' : 'Reactivar usuario',
      description: `¿Deseas ${currentStatus ? 'desactivar' : 'activar'} el acceso de ${user.nombre} ${user.apellido} al club?`,
      confirmLabel: currentStatus ? 'Desactivar' : 'Activar',
      variant: currentStatus ? 'warning' : 'primary',
      onConfirm: async () => {
        const success = await toggleUserStatus(user.id, currentStatus);
        if (success) {
          toast.success(currentStatus ? 'Cuenta desactivada.' : 'Cuenta activada.');
        }
      },
    });
  };

  const handleResetPassword = (user: User) => {
    requestConfirm({
      title: 'Restablecer contraseña',
      description: `Se restablecerá la clave temporal de ${user.nombre} ${user.apellido} a "Sportify2026!".`,
      confirmLabel: 'Restablecer clave',
      variant: 'warning',
      onConfirm: async () => {
        const success = await resetPassword(user.id);
        if (success) {
          toast.success('Contraseña restablecida exitosamente.');
        }
      },
    });
  };

  const handleDeleteUser = (user: User) => {
    requestConfirm({
      title: 'Eliminar usuario permanentemente',
      description: `Esta acción eliminará de forma definitiva a ${user.nombre} ${user.apellido} y su información asociada.`,
      confirmLabel: 'Sí, eliminar',
      variant: 'danger',
      onConfirm: async () => {
        const success = await deleteUser(user.id);
        if (success) {
          toast.success('Usuario eliminado.');
        }
      },
    });
  };

  const handlePromoteToClub = (user: User) => {
    requestConfirm({
      title: 'Promover deportista de ESCUELA a CLUB',
      description: `¿Confirmas la promoción de ${user.nombre} ${user.apellido} a la modalidad competitiva CLUB? Se calculará su categoría oficial por edad.`,
      confirmLabel: 'Promover a CLUB',
      variant: 'primary',
      onConfirm: async () => {
        const ok = await promoteUserToClub(user.id);
        if (ok) {
          toast.success(`${user.nombre} ${user.apellido} pasó a la modalidad CLUB.`);
        }
      },
    });
  };

  const openCategoryModal = (user: User) => {
    clearFormError();
    setCategoryModalUser(user);
    const isClub = user.modalidad === 'CLUB' || user.sedeId === 2;
    setSelectedModalitySedeId(isClub ? '2' : '1');
    setSelectedCategory(user.categoria || (isClub ? 'TRANSICION' : 'INTERMEDIO'));
  };

  const handleSaveCategory = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!categoryModalUser) return;
    setSaving(true);
    const ok = await assignUserCategory(
      categoryModalUser.id,
      selectedCategory,
      Number(selectedModalitySedeId)
    );
    setSaving(false);
    if (ok) {
      toast.success(`Categoría actualizada a ${selectedCategory}.`);
      closeCategoryDialog();
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    let success: boolean;
    const parsedSedeId = formData.sedeId ? Number(formData.sedeId) : null;
    const parsedBirthDate = formData.fechaNacimiento || null;
    const isAthlete = formData.rolNombre === UserRole.MIEMBRO;

    setSaving(true);
    if (editingUser) {
      const updateDto: UpdateUserDto = {
        nombre: formData.nombre,
        apellido: formData.apellido,
        correo: formData.correo,
        tipoDocumento: formData.tipoDocumento,
        numeroDocumento: formData.numeroDocumento.trim() || undefined,
        rolNombre: formData.rolNombre,
        sedeId: parsedSedeId,
        // Solo si se cambió: enviar la misma la dejaba como asignada a mano y ya no seguía la edad
        categoria:
          isAthlete && (formData.categoria !== initialCategory || parsedSedeId !== editingUser.sedeId)
            ? formData.categoria
            : undefined,
        fechaNacimiento: parsedBirthDate,
      };
      success = await updateUser(editingUser.id, updateDto);
    } else {
      const createDto: CreateUserDto = {
        nombre: formData.nombre,
        apellido: formData.apellido,
        correo: formData.correo,
        contrasena: formData.contrasena,
        tipoDocumento: formData.tipoDocumento,
        numeroDocumento: formData.numeroDocumento.trim() || undefined,
        rolNombre: formData.rolNombre,
        sedeId: parsedSedeId,
        categoria: (isAthlete && formData.categoria) || undefined,
        fechaNacimiento: parsedBirthDate,
      };
      success = await createUser(createDto);
    }
    setSaving(false);

    if (success) {
      setIsModalOpen(false);
    }
  };

  return (
    <div className="space-y-6">
      {/* Encabezado del Directorio */}
      <div className="border-b border-slate-800 pb-5 flex flex-wrap items-end justify-between gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Padrón Institucional ERP · Modalidades ESCUELA y CLUB
          </span>
          <h1 className="text-2xl sm:text-3xl font-bold text-slate-100 mt-0.5">
            Directorio de Usuarios y Miembros
          </h1>
          <p className="text-slate-400 text-sm mt-1">
            Segmentación por modalidad (ESCUELA / CLUB), categorías por edad, promoción deportiva, ficha médica y documentos CC/TI
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <button
            type="button"
            onClick={exportFilteredToExcelCsv}
            disabled={loading || filteredUsers.length === 0}
            className="flex items-center gap-2 px-4 py-2 bg-slate-800 hover:bg-slate-700 disabled:opacity-50 text-slate-100 border border-slate-700 rounded-xl text-xs font-semibold transition-colors"
          >
            <FileSpreadsheet size={16} className="text-emerald-400" />
            Exportar Excel (.csv)
          </button>
          {isAdmin && (
            <button
              type="button"
              onClick={() => handleOpenModal()}
              className="flex items-center gap-2 px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-xs font-semibold transition-colors shadow-sm"
            >
              <Plus size={16} />
              Nuevo Usuario
            </button>
          )}
        </div>
      </div>

      {/* Tarjetas de Contadores por Rol y Estado */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
        <div
          data-testid="counter-total"
          className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 flex items-center justify-between"
        >
          <div>
            <p className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
              Total Cuentas
            </p>
            <p className="text-2xl font-bold text-slate-100 mt-1">
              {counters.totalUsuarios}
            </p>
            <span className="inline-block mt-1.5 text-[11px] text-slate-400">
              {counters.usuariosActivos} activas · {counters.usuariosInactivos} inactivas
            </span>
          </div>
          <div className="w-10 h-10 rounded-xl bg-blue-500/15 border border-blue-500/25 flex items-center justify-center text-blue-400">
            <Users size={18} />
          </div>
        </div>

        <div
          data-testid="counter-miembros"
          className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 flex items-center justify-between"
        >
          <div>
            <p className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
              Deportistas / Miembros
            </p>
            <p className="text-2xl font-bold text-emerald-400 mt-1">
              {counters.miembrosTotal}
            </p>
            <span className="inline-block mt-1.5 text-[11px] text-emerald-300/90">
              {counters.miembrosActivos} activos · {counters.miembrosInactivos} inactivos
            </span>
          </div>
          <div className="w-10 h-10 rounded-xl bg-emerald-500/15 border border-emerald-500/25 flex items-center justify-center text-emerald-400">
            <Trophy size={18} />
          </div>
        </div>

        <div
          data-testid="counter-entrenadores"
          className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 flex items-center justify-between"
        >
          <div>
            <p className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
              Entrenadores
            </p>
            <p className="text-2xl font-bold text-slate-100 mt-1">
              {counters.entrenadores}
            </p>
            <span className="inline-block mt-1.5 text-[11px] text-sky-400">
              Cuerpo técnico
            </span>
          </div>
          <div className="w-10 h-10 rounded-xl bg-sky-500/15 border border-sky-500/25 flex items-center justify-center text-sky-400">
            <Dumbbell size={18} />
          </div>
        </div>

        <div
          data-testid="counter-contadores"
          className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 flex items-center justify-between"
        >
          <div>
            <p className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
              Contadores
            </p>
            <p className="text-2xl font-bold text-slate-100 mt-1">
              {counters.contadores}
            </p>
            <span className="inline-block mt-1.5 text-[11px] text-amber-400">
              Auditoría financiera
            </span>
          </div>
          <div className="w-10 h-10 rounded-xl bg-amber-500/15 border border-amber-500/25 flex items-center justify-center text-amber-400">
            <Calculator size={18} />
          </div>
        </div>

        <div
          data-testid="counter-admins"
          className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 flex items-center justify-between"
        >
          <div>
            <p className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
              Administradores
            </p>
            <p className="text-2xl font-bold text-slate-100 mt-1">
              {counters.administradores}
            </p>
            <span className="inline-block mt-1.5 text-[11px] text-purple-400">
              Dirección general
            </span>
          </div>
          <div className="w-10 h-10 rounded-xl bg-purple-500/15 border border-purple-500/25 flex items-center justify-center text-purple-400">
            <Shield size={18} />
          </div>
        </div>
      </div>

      {/* Barra de Filtros Combinables (Rol, Estado, Sede, Modalidad, Categoría y Edad Exacta) */}
      <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-4 space-y-3">
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3 items-center">
          <div className="relative lg:col-span-2">
            <Search
              size={15}
              className="absolute left-3 top-1/2 -translate-y-1/2 text-slate-500"
            />
            <input
              type="text"
              aria-label="Buscar usuario"
              placeholder="Buscar por nombre, documento CC/TI, correo, modalidad o categoría..."
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              className="w-full pl-9 pr-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-100 placeholder-slate-500 focus:outline-none focus:border-blue-500"
            />
          </div>

          <select
            aria-label="Filtrar por rol"
            value={roleFilter}
            onChange={(e) => setRoleFilter(e.target.value as UserRoleFilter)}
            className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
          >
            <option value="ALL">Todos los roles</option>
            <option value={UserRole.MIEMBRO}>Deportista / Miembro</option>
            <option value={UserRole.ENTRENADOR}>Entrenador</option>
            <option value={UserRole.CONTADOR}>Contador</option>
            <option value={UserRole.ADMIN}>Administrador</option>
          </select>

          <select
            aria-label="Filtrar por estado"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as UserStatusFilter)}
            className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
          >
            <option value="ALL">Todos los estados</option>
            <option value="ACTIVE">Solo activos</option>
            <option value="INACTIVE">Solo inactivos</option>
          </select>

          <div className="flex items-center gap-2">
            <select
              aria-label="Filtrar por sede"
              value={sedeFilter}
              onChange={(e) => setSedeFilter(e.target.value)}
              className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
            >
              <option value="ALL">Todas las sedes / modalidades</option>
              <option value="UNASSIGNED">Sin sede asignada</option>
              {locations.map((loc) => (
                <option key={loc.id} value={String(loc.id)}>
                  {loc.nombre}
                </option>
              ))}
            </select>

            {hasActiveFilters && (
              <button
                type="button"
                onClick={clearFilters}
                aria-label="Limpiar todos los filtros"
                title="Limpiar todos los filtros"
                className="shrink-0 p-2 rounded-lg bg-slate-800 hover:bg-slate-700 text-slate-300 border border-slate-700 transition-colors"
              >
                <FilterX size={15} />
              </button>
            )}
          </div>
        </div>

        {/* Segunda fila de filtros: Modalidad (ESCUELA/CLUB), Categoría por Edad y Edad Exacta */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 pt-2 border-t border-slate-800/70">
          <select
            aria-label="Filtrar por modalidad"
            value={modalidadFilter}
            onChange={(e) => setModalidadFilter(e.target.value)}
            className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
          >
            <option value="ALL">Todas las modalidades (ESCUELA y CLUB)</option>
            <option value="ESCUELA">ESCUELA (Formación Base)</option>
            <option value="CLUB">CLUB (Competitivo por Edad)</option>
          </select>

          <select
            aria-label="Filtrar por categoría deportiva"
            value={categoriaFilter}
            onChange={(e) => setCategoriaFilter(e.target.value)}
            className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
          >
            <option value="ALL">Todas las categorías deportivas</option>
            <optgroup label="Modalidad ESCUELA">
              {ESCUELA_CATEGORIES.map((cat) => (
                <option key={cat} value={cat}>
                  {cat}
                </option>
              ))}
            </optgroup>
            <optgroup label="Modalidad CLUB (Por Edad)">
              <option value="PRECLUB">PRECLUB (&lt; 7 años)</option>
              <option value="MENORES">MENORES (7 a 10 años)</option>
              <option value="TRANSICION">TRANSICION (11 a 13 años)</option>
              <option value="PREJUVENIL">PREJUVENIL (14 años)</option>
              <option value="JUVENIL">JUVENIL (15 a 17 años)</option>
              <option value="MAYORES">MAYORES (18+ años)</option>
            </optgroup>
          </select>

          <select
            aria-label="Filtrar por edad exacta"
            value={edadFilter}
            onChange={(e) => setEdadFilter(e.target.value)}
            className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-200 focus:outline-none focus:border-blue-500"
          >
            <option value="ALL">Todas las edades</option>
            {EXACT_AGES.map((age) => (
              <option key={age} value={String(age)}>
                {age} años {age >= 7 && age <= 10 ? '(Menores)' : age >= 11 && age <= 13 ? '(Transición)' : ''}
              </option>
            ))}
          </select>
        </div>

        <div className="mt-1 flex items-center justify-between text-[11px] text-slate-400">
          <span>
            Mostrando <strong className="text-slate-200">{filteredUsers.length}</strong> de{' '}
            <strong className="text-slate-200">{counters.totalUsuarios}</strong> registros
          </span>
          {hasActiveFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="text-blue-400 hover:text-blue-300 font-semibold"
            >
              Restablecer filtros
            </button>
          )}
        </div>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs">
          {error}
        </div>
      )}

      {/* Tabla del Padrón con Skeleton Loading */}
      <div className="bg-slate-900/90 rounded-xl border border-slate-800 overflow-hidden">
        <TableRegion captionId={captionId}>
          <table className="w-full text-left border-collapse">
            <caption id={captionId} className="sr-only">Usuarios del club</caption>
            <thead>
              <tr className="bg-slate-950/70 border-b border-slate-800 text-xs uppercase tracking-wider text-slate-400">
                <th scope="col" className="p-4 font-semibold">Nombre y Documento</th>
                <th scope="col" className="p-4 font-semibold">Correo</th>
                <th scope="col" className="p-4 font-semibold">Modalidad / Categoría</th>
                <th scope="col" className="p-4 font-semibold">Rol</th>
                <th scope="col" className="p-4 font-semibold text-center">Estado</th>
                <th scope="col" className="p-4 font-semibold text-center">Acciones</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                [1, 2, 3, 4].map((rowIdx) => (
                  <tr
                    key={rowIdx}
                    data-testid="users-skeleton-row"
                    className="border-b border-slate-800/70 animate-pulse"
                  >
                    <td className="p-4">
                      <div className="h-4 w-36 bg-slate-800 rounded" />
                    </td>
                    <td className="p-4">
                      <div className="h-4 w-44 bg-slate-800 rounded" />
                    </td>
                    <td className="p-4">
                      <div className="h-4 w-28 bg-slate-800 rounded" />
                    </td>
                    <td className="p-4">
                      <div className="h-6 w-24 bg-slate-800 rounded-full" />
                    </td>
                    <td className="p-4 text-center">
                      <div className="h-6 w-20 bg-slate-800 rounded-full mx-auto" />
                    </td>
                    <td className="p-4 text-center">
                      <div className="h-8 w-24 bg-slate-800 rounded-lg mx-auto" />
                    </td>
                  </tr>
                ))
              ) : filteredUsers.length === 0 ? (
                <tr>
                  <td colSpan={6} className="p-10 text-center">
                    <p className="text-sm font-semibold text-slate-300">
                      {hasActiveFilters
                        ? 'Ningún usuario coincide con los filtros seleccionados'
                        : 'No hay usuarios registrados en el padrón'}
                    </p>
                    <p className="text-xs text-slate-500 mt-1">
                      {hasActiveFilters
                        ? 'Prueba ajustando o restableciendo los criterios de búsqueda, modalidad, categoría o edad.'
                        : 'Utiliza el botón "Nuevo Usuario" para dar de alta integrantes en el club.'}
                    </p>
                  </td>
                </tr>
              ) : (
                filteredUsers.map((user) => {
                  const sedeName =
                    user.sedeNombre ||
                    (user.sedeId ? locationsMap.get(user.sedeId) : null) ||
                    'Sin sede';
                  const isClub = user.modalidad === 'CLUB' || user.sedeId === 2;

                  return (
                    <tr
                      key={user.id}
                      className="border-b border-slate-800/70 hover:bg-slate-800/40 transition-colors text-sm"
                    >
                      <td className="p-4">
                        <div className="font-semibold text-slate-100">
                          {user.nombre} {user.apellido}
                        </div>
                        <div className="flex flex-wrap items-center gap-1.5 mt-0.5 text-[11px] text-slate-400">
                          {user.numeroDocumento && (
                            <span className="font-mono">
                              {user.tipoDocumento || 'CC'}: {user.numeroDocumento}
                            </span>
                          )}
                          {user.requiereActualizarDocumento && (
                            <span className="inline-flex items-center gap-0.5 px-1.5 py-0.2 rounded bg-amber-500/15 text-amber-300 border border-amber-500/30 text-[10px] font-bold">
                              <AlertTriangle size={10} /> Doc. Provisional
                            </span>
                          )}
                          {user.edad !== null && user.edad !== undefined && (
                            <span className="text-blue-300 font-semibold">· {user.edad} años</span>
                          )}
                        </div>
                        {user.fechaNacimiento && (
                          <div className="text-[11px] text-amber-300/90 flex items-center gap-1 mt-0.5">
                            <Cake size={11} />
                            {new Date(`${user.fechaNacimiento.slice(0, 10)}T12:00:00`).toLocaleDateString(
                              'es-CO',
                              { day: '2-digit', month: 'short' }
                            )}
                          </div>
                        )}
                      </td>
                      <td className="p-4 text-slate-300">{user.correo}</td>
                      <td className="p-4 text-xs text-slate-300">
                        <div className="flex items-center gap-1.5">
                          <MapPin size={12} className="text-blue-400" />
                          <span className="font-semibold">{sedeName}</span>
                          <span
                            className={`px-1.5 py-0.5 rounded text-[10px] font-bold ${
                              isClub
                                ? 'bg-indigo-500/15 text-indigo-300 border border-indigo-500/30'
                                : 'bg-sky-500/15 text-sky-300 border border-sky-500/30'
                            }`}
                          >
                            {isClub ? 'CLUB' : 'ESCUELA'}
                          </span>
                        </div>
                        {user.categoria && (
                          <div className="mt-1 inline-flex items-center gap-1 px-2 py-0.5 rounded bg-slate-800 text-slate-200 border border-slate-700 text-[10px] font-bold">
                            <Tags size={10} className="text-emerald-400" />
                            {user.categoria}
                          </div>
                        )}
                      </td>
                      <td className="p-4">
                        <span
                          className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold border ${
                            user.rol === UserRole.ADMIN
                              ? 'bg-purple-500/15 text-purple-300 border-purple-500/30'
                              : user.rol === UserRole.ENTRENADOR
                                ? 'bg-sky-500/15 text-sky-300 border-sky-500/30'
                                : user.rol === UserRole.CONTADOR
                                  ? 'bg-amber-500/15 text-amber-300 border-amber-500/30'
                                  : 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30'
                          }`}
                        >
                          <Shield size={12} />
                          {user.rol}
                        </span>
                      </td>
                      <td className="p-4 text-center">
                        <span
                          className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold border ${
                            user.activo
                              ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30'
                              : 'bg-rose-500/15 text-rose-300 border-rose-500/30'
                          }`}
                        >
                          {user.activo ? <Check size={12} /> : <X size={12} />}
                          {user.activo ? 'Activo' : 'Inactivo'}
                        </span>
                      </td>
                      <td className="p-4 text-center">
                        <div className="flex justify-center flex-wrap gap-1">
                          {/* Ficha Médica y Acudientes (ADMIN edita, ENTRENADOR consulta) */}
                          {canManageCategories && user.rol === UserRole.MIEMBRO && (
                            <button
                              type="button"
                              onClick={() => setMedicalModalUser(user)}
                              className="p-2 text-rose-300 hover:bg-rose-500/15 rounded-lg transition-colors"
                              aria-label={`${isCoach ? 'Consultar' : 'Ver o editar'} ficha médica de ${user.nombre} ${user.apellido}`}
                              title={
                                isCoach
                                  ? 'Consultar ficha médica y acudientes (solo lectura)'
                                  : 'Ver / Editar ficha médica y acudientes'
                              }
                            >
                              <HeartPulse size={16} />
                            </button>
                          )}

                          {/* Promover de ESCUELA a CLUB (ADMIN y ENTRENADOR) */}
                          {canManageCategories && user.rol === UserRole.MIEMBRO && !isClub && (
                            <button
                              type="button"
                              onClick={() => handlePromoteToClub(user)}
                              className="p-2 text-emerald-300 hover:bg-emerald-500/15 rounded-lg transition-colors"
                              aria-label={`Promover a ${user.nombre} ${user.apellido} de ESCUELA a CLUB`}
                              title="Promover de ESCUELA a CLUB"
                            >
                              <ArrowUpRight size={16} />
                            </button>
                          )}

                          {/* Reasignar categoría manualmente (ADMIN y ENTRENADOR) */}
                          {canManageCategories && user.rol === UserRole.MIEMBRO && (
                            <button
                              type="button"
                              onClick={() => openCategoryModal(user)}
                              className="p-2 text-indigo-300 hover:bg-indigo-500/15 rounded-lg transition-colors"
                              aria-label={`Reasignar categoría deportiva de ${user.nombre} ${user.apellido}`}
                              title="Reasignar categoría deportiva"
                            >
                              <Tags size={16} />
                            </button>
                          )}

                          {isAdmin && user.solicitaCambioClave && (
                            <button
                              type="button"
                              onClick={() => handleResetPassword(user)}
                              className="p-2 text-amber-300 hover:bg-amber-500/20 rounded-lg transition-colors border border-amber-500/30 bg-amber-500/10"
                              aria-label={`Restablecer la contraseña de ${user.nombre} ${user.apellido} (lo solicitó)`}
                              title="El usuario solicitó restablecer su contraseña"
                            >
                              <Key size={16} />
                            </button>
                          )}
                          {isAdmin && (
                            <>
                              <button
                                type="button"
                                onClick={() => handleOpenModal(user)}
                                className="p-2 text-blue-400 hover:bg-blue-500/15 rounded-lg transition-colors"
                                aria-label={`Editar usuario ${user.nombre} ${user.apellido}`}
                                title="Editar usuario"
                              >
                                <Edit size={16} />
                              </button>
                              <button
                                type="button"
                                onClick={() => handleStatusToggle(user)}
                                className={`p-2 rounded-lg transition-colors ${
                                  user.activo
                                    ? 'text-rose-400 hover:bg-rose-500/15'
                                    : 'text-emerald-400 hover:bg-emerald-500/15'
                                }`}
                                aria-label={`${user.activo ? 'Desactivar' : 'Activar'} usuario ${user.nombre} ${user.apellido}`}
                                title={user.activo ? 'Desactivar usuario' : 'Activar usuario'}
                              >
                                {user.activo ? <UserX size={16} /> : <UserCheck size={16} />}
                              </button>
                              <button
                                type="button"
                                onClick={() => handleDeleteUser(user)}
                                className="p-2 text-rose-400 hover:bg-rose-500/20 rounded-lg transition-colors"
                                aria-label={`Eliminar permanentemente al usuario ${user.nombre} ${user.apellido}`}
                                title="Eliminar usuario permanentemente"
                              >
                                <Trash2 size={16} />
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </TableRegion>
      </div>

      {/* Reasignar Categoría Manualmente (ADMIN y ENTRENADOR) */}
      <dialog
        ref={categoryDialogRef}
        aria-labelledby="category-dialog-title"
        onClose={() => setCategoryModalUser(null)}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {categoryModalUser && (
          <div className="space-y-4">
            <div className="flex items-center justify-between border-b border-slate-800 pb-3">
              <h1 id="category-dialog-title" className="text-base font-bold text-slate-100">
                Reasignar Categoría · {categoryModalUser.nombre} {categoryModalUser.apellido}
              </h1>
              <button
                type="button"
                onClick={closeCategoryDialog}
                aria-label="Cerrar reasignación de categoría"
                className="text-slate-400 hover:text-slate-200"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="text-xs text-slate-400">
              Permite asignar o promover manualmente la categoría del deportista (por ejemplo, un menor sobresaliente que entrena con Transición).
            </p>
            <form onSubmit={handleSaveCategory} className="space-y-4">
              <div>
                <label htmlFor="modality-dialog-sede" className="block text-xs font-semibold text-slate-300 mb-1">
                  Modalidad Destino
                </label>
                <select
                  ref={markAutofocus}
                  id="modality-dialog-sede"
                  value={selectedModalitySedeId}
                  onChange={(e) => {
                    const nextMod = e.target.value;
                    setSelectedModalitySedeId(nextMod);
                    setSelectedCategory(nextMod === '2' ? 'TRANSICION' : 'INTERMEDIO');
                  }}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
                >
                  <option value="1">ESCUELA (Id=1)</option>
                  <option value="2">CLUB (Id=2)</option>
                </select>
              </div>
              <div>
                <label htmlFor="modality-dialog-categoria" className="block text-xs font-semibold text-slate-300 mb-1">
                  Categoría Deportiva
                </label>
                <select
                  id="modality-dialog-categoria"
                  value={selectedCategory}
                  onChange={(e) => setSelectedCategory(e.target.value)}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
                >
                  {(selectedModalitySedeId === '2' ? CLUB_CATEGORIES : ESCUELA_CATEGORIES).map(
                    (cat) => (
                      <option key={cat} value={cat}>
                        {cat}
                      </option>
                    )
                  )}
                </select>
              </div>
              <FormError message={formError} />
              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={closeCategoryDialog}
                  className="px-4 py-2 text-xs font-semibold bg-slate-800 text-slate-300 rounded-xl"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-xl"
                >
                  Guardar Categoría
                </button>
              </div>
            </form>
          </div>
        )}
      </dialog>

      {/* Diálogo nativo Crear / Editar Usuario */}
      <dialog
        ref={userDialogRef}
        aria-labelledby={userModalTitleId}
        onClose={() => {
          if (isModalOpen && !userDialogRef.current?.open) {
            setIsModalOpen(false);
          }
        }}
        className="m-auto w-[calc(100%-2rem)] max-w-lg max-h-[90vh] overflow-y-auto rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {isModalOpen && (
          <>
            <div className="flex items-center justify-between border-b border-slate-800 pb-3 mb-4">
              <h1 id={userModalTitleId} className="text-lg font-bold text-slate-100">
                {editingUser ? 'Editar Usuario' : 'Nuevo Usuario'}
              </h1>
              <button
                type="button"
                onClick={() => setIsModalOpen(false)}
                aria-label="Cerrar formulario de usuario"
                className="text-slate-400 hover:text-slate-200 p-1"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <div className="grid grid-cols-2 gap-4">
                <div>
                  <label htmlFor="user-form-nombre" className="block text-xs font-semibold text-slate-300 mb-1">
                    Nombre
                  </label>
                  <input
                    ref={markAutofocus}
                    id="user-form-nombre"
                    type="text"
                    required
                    maxLength={100}
                    value={formData.nombre}
                    onChange={(e) => setFormData({ ...formData, nombre: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  />
                </div>
                <div>
                  <label htmlFor="user-form-apellido" className="block text-xs font-semibold text-slate-300 mb-1">
                    Apellido
                  </label>
                  <input
                    id="user-form-apellido"
                    type="text"
                    required
                    maxLength={100}
                    value={formData.apellido}
                    onChange={(e) => setFormData({ ...formData, apellido: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  />
                </div>
              </div>

              <div className="grid grid-cols-2 gap-4">
                <div>
                  <label htmlFor="user-form-tipo-documento" className="block text-xs font-semibold text-slate-300 mb-1">
                    Tipo Documento (CC / TI)
                  </label>
                  <select
                    id="user-form-tipo-documento"
                    value={formData.tipoDocumento}
                    onChange={(e) => setFormData({ ...formData, tipoDocumento: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  >
                    <option value="CC">CC — Cédula de Ciudadanía</option>
                    <option value="TI">TI — Tarjeta de Identidad</option>
                  </select>
                </div>
                <div>
                  <label
                    htmlFor="user-form-numero-documento"
                    className="block text-xs font-semibold text-slate-300 mb-1"
                  >
                    Número de Documento
                  </label>
                  <input
                    id="user-form-numero-documento"
                    name="numeroDocumento"
                    type="text"
                    placeholder="Ej. 1020304050"
                    aria-describedby="user-form-numero-documento-hint"
                    {...documentNumberInputProps({ allowProvisional: true })}
                    value={formData.numeroDocumento}
                    onChange={(e) => setFormData({ ...formData, numeroDocumento: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none [&:user-invalid]:border-red-500"
                  />
                  <p id="user-form-numero-documento-hint" className="mt-1 text-[11px] text-slate-400">
                    {DOCUMENT_NUMBER_HINT} Vacío asigna uno provisional.
                  </p>
                </div>
              </div>

              <div>
                <label htmlFor="user-form-email" className="block text-xs font-semibold text-slate-300 mb-1">
                  Correo Electrónico
                </label>
                <input
                  id="user-form-email"
                  type="email"
                  required
                  maxLength={256}
                  autoComplete="off"
                  spellCheck={false}
                  value={formData.correo}
                  onChange={(e) => setFormData({ ...formData, correo: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                />
              </div>

              {!editingUser && (
                <div>
                  <label htmlFor="user-form-password" className="block text-xs font-semibold text-slate-300 mb-1">
                    Contraseña
                  </label>
                  <input
                    id="user-form-password"
                    type="password"
                    {...newPasswordInputProps}
                    required
                    aria-describedby="user-form-password-hint"
                    value={formData.contrasena}
                    onChange={(e) => setFormData({ ...formData, contrasena: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  />
                  <p id="user-form-password-hint" className="mt-1 text-[11px] text-slate-400">
                    {PASSWORD_HINT}
                  </p>
                </div>
              )}

              <div className="grid grid-cols-2 gap-4">
                <div>
                  <label htmlFor="user-form-rol" className="block text-xs font-semibold text-slate-300 mb-1">
                    Rol
                  </label>
                  <select
                    id="user-form-rol"
                    value={formData.rolNombre}
                    onChange={(e) =>
                      setFormData({ ...formData, rolNombre: e.target.value as UserRole })
                    }
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  >
                    <option value={UserRole.ADMIN}>Administrador</option>
                    <option value={UserRole.CONTADOR}>Contador</option>
                    <option value={UserRole.ENTRENADOR}>Entrenador</option>
                    <option value={UserRole.MIEMBRO}>Miembro</option>
                  </select>
                </div>

                <div>
                  <label htmlFor="user-form-sede" className="block text-xs font-semibold text-slate-300 mb-1">
                    Modalidad / Sede
                  </label>
                  <select
                    id="user-form-sede"
                    value={formData.sedeId}
                    onChange={(e) =>
                      setFormData({
                        ...formData,
                        sedeId: e.target.value,
                        categoria: defaultCategory(e.target.value),
                      })
                    }
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  >
                    <option value="">Sin sede</option>
                    {locations.length > 0 ? (
                      locations
                        .filter((loc) => loc.activo || loc.id === editingUser?.sedeId)
                        .map((loc) => (
                          <option key={loc.id} value={String(loc.id)}>
                            {loc.activo ? loc.nombre : `${loc.nombre} (inactiva)`}
                          </option>
                        ))
                    ) : (
                      <>
                        <option value="1">ESCUELA (Id=1)</option>
                        <option value="2">CLUB (Id=2)</option>
                      </>
                    )}
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-2 gap-4">
                {/* La categoría es de los deportistas; en CLUB sale de la edad si no se elige una */}
                {formData.rolNombre === UserRole.MIEMBRO && (
                  <div>
                    <label htmlFor="user-form-categoria" className="block text-xs font-semibold text-slate-300 mb-1">
                      Categoría Deportiva
                    </label>
                    <select
                      id="user-form-categoria"
                      value={formData.categoria}
                      aria-describedby={isClubSede(formData.sedeId) ? 'user-form-categoria-hint' : undefined}
                      onChange={(e) => setFormData({ ...formData, categoria: e.target.value })}
                      className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                    >
                      {isClubSede(formData.sedeId) && (
                        <option value={AUTOMATIC_CATEGORY}>Según la edad (automática)</option>
                      )}
                      {(isClubSede(formData.sedeId) ? CLUB_CATEGORIES : ESCUELA_CATEGORIES).map((cat) => (
                        <option key={cat} value={cat}>
                          {cat}
                        </option>
                      ))}
                    </select>
                    {isClubSede(formData.sedeId) && (
                      <p id="user-form-categoria-hint" className="mt-1 text-[11px] text-slate-400">
                        Se calcula con la fecha de nacimiento; sin ella queda en MAYORES.
                      </p>
                    )}
                  </div>
                )}

                <div>
                  <label htmlFor="user-form-fecha-nacimiento" className="block text-xs font-semibold text-slate-300 mb-1">
                    Fecha de Nacimiento
                  </label>
                  <input
                    id="user-form-fecha-nacimiento"
                    type="date"
                    {...birthDateInputProps()}
                    autoComplete="off"
                    value={formData.fechaNacimiento}
                    onChange={(e) => setFormData({ ...formData, fechaNacimiento: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-lg text-sm text-slate-100 focus:border-blue-500 outline-none"
                  />
                </div>
              </div>

              <FormError message={formError} />
              <div className="flex justify-end gap-3 pt-3">
                <button
                  type="button"
                  onClick={() => setIsModalOpen(false)}
                  className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl transition-colors"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-xl transition-colors"
                >
                  {editingUser ? 'Guardar Cambios' : 'Crear Usuario'}
                </button>
              </div>
            </form>
          </>
        )}
      </dialog>

      <MedicalRecordModal
        open={!!medicalModalUser}
        targetUser={medicalModalUser}
        readOnly={isCoach}
        isOwnRecord={false}
        onClose={() => setMedicalModalUser(null)}
        onSaved={fetchUsers}
      />

      <ConfirmDialogModal {...confirmDialogProps} />
    </div>
  );
}
