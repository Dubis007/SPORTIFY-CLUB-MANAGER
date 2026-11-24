import { useState } from 'react';
import { QrCode, Search } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { UserRole } from '../../models';
import VirtualCarnetCard from '../../components/carnet/VirtualCarnetCard';

export default function VirtualCarnetPage() {
  const { user } = useAuth();
  const isAdmin = user?.rol === UserRole.ADMIN;
  const [inspectUserIdInput, setInspectUserIdInput] = useState<string>('');
  const [inspectedUserId, setInspectedUserId] = useState<number | undefined>(undefined);

  const handleInspectUser = (e: React.FormEvent) => {
    e.preventDefault();
    const id = parseInt(inspectUserIdInput, 10);
    if (id > 0) {
      setInspectedUserId(id);
    } else {
      setInspectedUserId(undefined);
    }
  };

  return (
    <div className="space-y-6">
      <div className="border-b border-slate-800 pb-4 flex flex-wrap items-end justify-between gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Identificación Institucional para los 4 Roles
          </span>
          <h1 className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2">
            <QrCode size={24} className="text-blue-400" /> Mi Carnet Virtual y Código QR
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Credencial oficial con fotografía protegida y validación pública por Código QR para beneficios comerciales y acceso deportivo.
          </p>
        </div>
      </div>

      {/* Carnet propio del usuario autenticado */}
      <VirtualCarnetCard allowPhotoUpload={true} />

      {/* Si es ADMIN: puede consultar y actualizar la foto del carnet de cualquier integrante por ID */}
      {isAdmin && (
        <div className="bg-slate-900/90 border border-slate-800 rounded-2xl p-5 space-y-4">
          <div>
            <h2 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <Search size={16} className="text-blue-400" /> Gestión Administrativa de Carnets por ID de Usuario
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Como Administrador puedes inspeccionar el carnet virtual y actualizar la fotografía de cualquier integrante del club.
            </p>
          </div>

          <form onSubmit={handleInspectUser} className="flex flex-wrap items-center gap-2.5 max-w-md">
            <input
              type="number"
              min={1}
              placeholder="ID del usuario (ej. 4)"
              value={inspectUserIdInput}
              onChange={(e) => setInspectUserIdInput(e.target.value)}
              className="flex-1 px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            />
            <button
              type="submit"
              className="px-4 py-2 bg-blue-600 hover:bg-blue-500 text-white rounded-xl text-xs font-semibold"
            >
              Consultar Carnet
            </button>
          </form>

          {inspectedUserId && (
            <div className="pt-2">
              <VirtualCarnetCard targetUserId={inspectedUserId} allowPhotoUpload={true} />
            </div>
          )}
        </div>
      )}
    </div>
  );
}
