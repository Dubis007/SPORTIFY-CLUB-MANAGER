import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Mail, Lock, AlertCircle, ArrowRight, Clock } from 'lucide-react';
import { useLoginViewModel } from '../../viewmodels/useLoginViewModel';
import { readSessionNotice } from '../../utils/sessionStore';
import { loginSchema } from '../../validations/schemas';
// Se importa como recurso del código: si el archivo falta, la compilación falla en lugar de mostrar un logo roto
import sportifyLogo from '../../assets/sportify-logo.svg';

type LoginFormInputs = z.infer<typeof loginSchema>;

export default function LoginPage() {
  const { handleLogin, loading, error } = useLoginViewModel();
  const [notice] = useState(readSessionNotice);

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<LoginFormInputs>({
    resolver: zodResolver(loginSchema),
  });

  const onSubmit = (data: LoginFormInputs) => {
    handleLogin(data.correo, data.contrasena);
  };

  return (
    <main className="min-h-screen flex items-center justify-center bg-slate-950 py-12 px-4 sm:px-6 lg:px-8 relative overflow-hidden">
      {/* Iluminación ambiental Glassmorphism flotante */}
      <div className="pointer-events-none absolute -top-36 left-1/2 -translate-x-1/2 w-[720px] h-[380px] bg-blue-600/20 blur-[140px] rounded-full" />
      <div className="pointer-events-none absolute -bottom-32 right-1/4 w-[420px] h-[260px] bg-emerald-500/10 blur-[120px] rounded-full" />

      <div
        data-testid="login-glass-card"
        className="max-w-md w-full bg-slate-900/70 backdrop-blur-2xl rounded-3xl shadow-[0_25px_70px_-15px_rgba(0,0,0,0.75)] border border-white/10 ring-1 ring-blue-500/20 overflow-hidden relative z-10 transition-all"
      >
        {/* Header Corporativo Glassmorphism */}
        <div className="px-8 pt-8 pb-6 text-center border-b border-white/10 bg-slate-950/40 backdrop-blur-md">
          <div className="w-14 h-14 mx-auto rounded-2xl bg-blue-600/20 border border-blue-400/30 flex items-center justify-center text-blue-400 mb-4 shadow-inner">
            <img
              src={sportifyLogo}
              alt="Logotipo institucional de Sportify Club Manager"
              width={28}
              height={28}
              className="w-7 h-7"
            />
          </div>
          <div className="inline-flex items-center gap-2 px-2.5 py-0.5 rounded-full bg-slate-900/80 border border-white/10 text-[11px] font-semibold uppercase tracking-widest text-blue-300 mb-2">
            Enterprise Sports ERP · Colombia UTC-5
          </div>
          <h1 className="font-bold text-slate-100 text-2xl tracking-tight">SPORTIFY CLUB MANAGER</h1>
          <p className="text-slate-300 text-xs mt-1">
            Plataforma Integral de Gestión Deportiva, Financiera y Control de Sesiones
          </p>
        </div>

        {/* Formulario Flotante */}
        <div className="p-8">
          {notice && !error && (
            <div
              role="alert"
              className="bg-amber-500/15 border border-amber-500/30 text-amber-300 rounded-xl p-3.5 mb-6 text-xs font-medium flex items-center gap-2.5 backdrop-blur-sm"
            >
              <Clock size={16} className="shrink-0 text-amber-400" aria-hidden="true" />
              <span>{notice}</span>
            </div>
          )}
          {error && (
            <div
              role="alert"
              className="bg-rose-500/15 border border-rose-500/30 text-rose-300 rounded-xl p-3.5 mb-6 text-xs font-medium flex items-center gap-2.5 backdrop-blur-sm"
            >
              <AlertCircle size={16} className="shrink-0 text-rose-400" aria-hidden="true" />
              <span>{error}</span>
            </div>
          )}

          <form onSubmit={handleSubmit(onSubmit)} className="space-y-5" noValidate>
            <div>
              <label htmlFor="correo" className="block text-xs font-semibold uppercase tracking-wider text-slate-200 mb-2">
                Correo Institucional
              </label>
              <div
                className={`flex items-center bg-slate-950/80 backdrop-blur-md border ${
                  errors.correo ? 'border-rose-500/80' : 'border-white/15'
                } rounded-xl overflow-hidden focus-within:border-blue-400 focus-within:ring-2 focus-within:ring-blue-400/30 transition-all`}
              >
                <span className="pl-3.5 pr-2 text-slate-400" aria-hidden="true">
                  <Mail size={17} />
                </span>
                <input
                  id="correo"
                  type="email"
                  autoComplete="email"
                  aria-invalid={!!errors.correo}
                  aria-describedby={errors.correo ? 'correo-error' : undefined}
                  className="w-full px-2.5 py-3 outline-none text-sm text-slate-100 bg-transparent placeholder-slate-400"
                  placeholder="usuario@sportify.com"
                  {...register('correo')}
                />
              </div>
              {errors.correo && (
                <p id="correo-error" className="text-rose-300 text-xs mt-1.5 font-medium">
                  {errors.correo.message}
                </p>
              )}
            </div>

            <div>
              <div className="flex items-center justify-between mb-2">
                <label htmlFor="contrasena" className="block text-xs font-semibold uppercase tracking-wider text-slate-200">
                  Contraseña
                </label>
                <Link
                  to="/forgot-password"
                  className="text-xs font-medium text-blue-300 hover:text-blue-200 transition-colors"
                >
                  ¿Olvidaste tu contraseña?
                </Link>
              </div>
              <div
                className={`flex items-center bg-slate-950/80 backdrop-blur-md border ${
                  errors.contrasena ? 'border-rose-500/80' : 'border-white/15'
                } rounded-xl overflow-hidden focus-within:border-blue-400 focus-within:ring-2 focus-within:ring-blue-400/30 transition-all`}
              >
                <span className="pl-3.5 pr-2 text-slate-400" aria-hidden="true">
                  <Lock size={17} />
                </span>
                <input
                  id="contrasena"
                  type="password"
                  autoComplete="current-password"
                  aria-invalid={!!errors.contrasena}
                  aria-describedby={errors.contrasena ? 'contrasena-error' : undefined}
                  className="w-full px-2.5 py-3 outline-none text-sm text-slate-100 bg-transparent placeholder-slate-400"
                  placeholder="••••••••"
                  {...register('contrasena')}
                />
              </div>
              {errors.contrasena && (
                <p id="contrasena-error" className="text-rose-300 text-xs mt-1.5 font-medium">
                  {errors.contrasena.message}
                </p>
              )}
            </div>

            <button
              type="submit"
              disabled={loading}
              className="w-full bg-blue-600 hover:bg-blue-700 disabled:opacity-60 text-white font-semibold py-3 px-4 rounded-xl transition-all shadow-lg shadow-blue-950/60 flex items-center justify-center gap-2 text-sm"
            >
              <span>{loading ? 'Verificando credenciales...' : 'Iniciar Sesión en ERP'}</span>
              {!loading && <ArrowRight size={16} aria-hidden="true" />}
            </button>
          </form>

          <div className="mt-6 pt-4 border-t border-white/10 flex items-center justify-center gap-1.5 text-[11px] text-slate-400">
            <Clock size={12} className="text-blue-400" aria-hidden="true" />
            <span>Zona horaria oficial sincronizada: America/Bogota (UTC-5)</span>
          </div>
        </div>
      </div>
    </main>
  );
}
