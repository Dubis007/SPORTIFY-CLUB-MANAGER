# Guía de Instalación — SPORTIFY CLUB MANAGER

> **Última actualización:** 2026-12-04  
> **Arquitectura vigente:** API REST `.NET 10` (`:5000`, Multi-Club SaaS con `SUPERADMIN`) + Microservicios Node/TypeScript MS1 Auth (`:5101`) y MS2 Analítica (`:5102`) + Frontend React/Vite (`:5173`) + MariaDB/MySQL (`:3306`).

---

## Requisitos del Sistema

| Herramienta | Versión Mínima | Notas |
| :--- | :--- | :--- |
| **.NET SDK** | `10.x` | Requerido para compilar y ejecutar `Sportify.Api` y `Sportify.Tests` |
| **Node.js** | `22.12+ LTS` | Requerido por Vitest 5, Vite y los microservicios (`tsx`) |
| **MariaDB / MySQL** | MariaDB `10.4+` (XAMPP) o MySQL `8.4` | Puerto local `3306` por defecto |
| **Git** | `2.x` | Control de versiones |
| **Docker Desktop** *(opcional)* | Última estable | Solo si deseas levantar todo en contenedores (ver `docs/ciclo-vida/07_docker_wsl_ubuntu.md`) |

---

## Paso 1 — Clonar el Repositorio

```powershell
git clone https://github.com/[usuario]/sportify-club-manager.git
cd SPORTIFY-CLUB-MANAGER
```

---

## Paso 2 — Iniciar la Base de Datos (XAMPP / MariaDB)

1. Abre **XAMPP Control Panel** e inicia el servicio **MySQL** (puerto `3306`).
2. **No es necesario ejecutar scripts SQL manualmente:** al iniciar `Sportify.Api` en entorno `Development`, la aplicación verifica/crea la base `sportify_db`, asegura las tablas y columnas incrementales (incluyendo condiciones pactadas de membresías, fichas médicas, liquidaciones, saldo a favor y bitácora) y siembra los datos base (roles, modalidades oficiales `ESCUELA`/`CLUB`, planes iniciales y cuentas base).

---

## Paso 3 — Configurar Variables de Entorno y Secretos

### Backend (`.NET 10` — `backend/Sportify.Api`)

En entorno local (`Development`), `dotnet run` funciona sin crear archivos adicionales tomando la configuración de desarrollo de `appsettings.Development.json` y conectando por defecto a MariaDB en `127.0.0.1:3306` (`sportify_db`).

Para personalizar conexión o llaves locales, crea `backend/Sportify.Api/appsettings.Local.json` (ignorado por Git) a partir de `appsettings.Example.json`, o define estas variables de entorno:

| Variable | Propósito |
| :--- | :--- |
| `SPORTIFY_MYSQL_CONNECTION` | Cadena de conexión a MariaDB/MySQL |
| `JwtSettings__Secret` | Secreto HMAC-SHA256 para firmar JWT (mínimo 32 caracteres) |
| `EncryptionSettings__MasterKey` | Llave maestra AES-256-GCM para cifrado en reposo de datos sensibles (mínimo 32 caracteres) |
| `Cors__AllowedOrigins__0` | Origen permitido del frontend (por defecto `http://localhost:5173`) |
| `Microservices__Ms1AuthUrl` | URL de MS1 Auth (por defecto `http://localhost:5101`) |
| `Microservices__Ms2ReportsUrl` | URL de MS2 Analítica (por defecto `http://localhost:5102`) |
| `SuperAdmin__Email` | Correo de la cuenta propietaria `SUPERADMIN` (por defecto `superadmin@sportify.com`) |
| `SuperAdmin__InitialPassword` | Contraseña inicial robusta para aprovisionar `SUPERADMIN` en entornos productivos nuevos |

> **Importante para producción:** fuera de `Development`, tanto la API como los microservicios **rechazan arrancar** si faltan `JwtSettings__Secret`/`JWT_SECRET` o `EncryptionSettings__MasterKey`, si son cortas o si usan valores de ejemplo. Genera secretos propios con `openssl rand -base64 48` y **no cambies la llave AES** una vez que existan datos cifrados en base de datos. Para el modelo de comercialización, aislamiento por club y suspensión en cascada, consulta [`docs/arquitectura/guia_licencias_saas.md`](guia_licencias_saas.md).

### Microservicios (`backend/microservice`)

Revisa `backend/microservice/.env.example`. Por defecto en desarrollo escuchan en `5101` (MS1) y `5102` (MS2), consumen `CORE_API_URL=http://localhost:5000` y restringen CORS a `http://localhost:5173`. Si corres el frontend en otro puerto, define `CORS_ALLOWED_ORIGINS`.

### Frontend (`frontend`)

Si necesitas apuntar a puertos distintos a los locales por defecto (`5000`, `5101`, `5102`), crea `frontend/.env.local` (ignorado por Git):

```env
VITE_API_URL=http://localhost:5000
VITE_MS1_AUTH_URL=http://localhost:5101
VITE_MS2_REPORTS_URL=http://localhost:5102
```

> Nunca guardes llaves privadas ni secretos en variables `VITE_*`, ya que Vite las incrusta en el paquete del navegador.

---

## Paso 4 — Levantar los Servicios en Desarrollo (3 Terminales)

### Terminal 1 — Backend API (`.NET 10`)

```powershell
cd backend\Sportify.Api
dotnet run
```

- API disponible en: `http://localhost:5000`
- Estado de salud: `http://localhost:5000/health`
- Documentación Swagger (solo en `Development`): `http://localhost:5000/swagger`

### Terminal 2 — Microservicios MS1 Auth y MS2 Analítica

```powershell
cd backend\microservice
npm install   # solo la primera vez o cuando cambien dependencias
npm run start:all
```

- **MS1 (Validación JWT / Sesiones):** `http://localhost:5101`
- **MS2 (Analítica Financiera y Operativa):** `http://localhost:5102`

*(Opcional: para recarga automática individual puedes abrir dos terminales y ejecutar `npm run dev:ms1` y `npm run dev:ms2`).*

### Terminal 3 — Frontend React + Vite

```powershell
cd frontend
npm install   # solo la primera vez o cuando cambie package-lock.json (usar npm ci para replicar el lockfile exacto)
npm run dev
```

- Aplicación web disponible en: `http://localhost:5173`

---

## Paso 5 — Verificar la Instalación

1. Comprueba el estado de los servicios:
   - API: `http://localhost:5000/health` (`200 OK`)
   - MS1: `http://localhost:5101/health` (`200 OK`)
   - MS2: `http://localhost:5102/health` (`200 OK`)
2. Abre `http://localhost:5173` en el navegador e inicia sesión con una de las cuentas sembradas en desarrollo:

| Rol | Correo inicial de desarrollo |
| :--- | :--- |
| **SUPERADMIN** | `superadmin@sportify.com` |
| **ADMIN** | `admin@sportify.com` |
| **CONTADOR** | `contador@sportify.com` |
| **ENTRENADOR** | `entrenador@sportify.com` |
| **MIEMBRO** | `miembro@sportify.com` |

> Las contraseñas iniciales de desarrollo se inicializan únicamente en entornos locales nuevos y **no se publican en esta guía**; cámbialas desde el módulo de perfil o restablecimiento antes de cualquier despliegue. En `Development`, `MultiClubBootstrapHostedService` asegura automáticamente el esquema multi-club (`Clubes`, `PagosLicenciaClub`, `ClubId`, `Sedes.CodigoOficial`), el rol `SUPERADMIN` y la cuenta inicial `superadmin@sportify.com`.

---

## Paso 6 — Ejecutar Pruebas y Auditorías Locales

Ejecuta los pasos pesados uno a la vez (especialmente en equipos con memoria limitada):

```powershell
# 1. Backend (.NET 10) — usar -c Release si dotnet run (Debug) está activo en otra terminal
dotnet test backend/Sportify.Tests/Sportify.Tests.csproj -c Release
dotnet list backend/Sportify.slnx package --vulnerable --include-transitive

# 2. Microservicios (MS1 + MS2)
npm --prefix backend/microservice run typecheck
npm --prefix backend/microservice run test
npm --prefix backend/microservice audit

# 3. Frontend (React + Vite)
npm --prefix frontend run typecheck
npx --prefix frontend vitest run --maxWorkers=2
npm --prefix frontend run lint
npm --prefix frontend run build
npm --prefix frontend audit
```

---

## Estructura Relevante de Configuración y Archivos

```text
SPORTIFY-CLUB-MANAGER/
├── backend/
│   ├── Sportify.Api/
│   │   ├── appsettings.json              # Configuración base (sin secretos)
│   │   ├── appsettings.Development.json  # Valores exclusivos de desarrollo local
│   │   ├── appsettings.Example.json      # Plantilla para configuración local/producción
│   │   └── App_Data/comprobantes/        # Comprobantes y fotos fuera de wwwroot (ignorado en Git)
│   └── microservice/
│       ├── .env.example                  # Variables de MS1 y MS2
│       ├── microservicio1/               # MS1 Auth (:5101)
│       └── microservicio2/               # MS2 Analítica (:5102)
└── frontend/
    ├── .env.local                        # Sobrescritura local opcional (ignorado en Git)
    └── src/
```

---

## Solución de Problemas Comunes

### 1. «Sin conexión con la analítica» / «Sin datos» en el panel de Administrador o Contador
- Verifica que el **Microservicio 2** esté ejecutándose en `http://localhost:5102` (`npm --prefix backend/microservice run start:all`).
- Cuando MS2 está apagado o no responde, la interfaz muestra intencionalmente **«Sin datos»** y nunca inventa ni copia cifras locales.

### 2. «No fue posible cargar el detalle de esta alerta» o respuestas `404` tras actualizar código
- Si tu terminal del backend llevaba abierta desde antes de traer cambios nuevos, detén `Sportify.Api` (`Ctrl+C`) y vuelve a ejecutar `dotnet run` para recompilar el binario con los endpoints vigentes.

### 3. Error de conexión a MariaDB / MySQL
- Confirma que MySQL esté iniciado en XAMPP en el puerto `3306` y que `SPORTIFY_MYSQL_CONNECTION` (si está definida) apunte a la base correcta.

### 4. Error de CORS en navegador hacia `:5101` o `:5102`
- MS1 y MS2 solo aceptan peticiones desde los orígenes declarados en `CORS_ALLOWED_ORIGINS` (por defecto `http://localhost:5173`). Si usas otro puerto o dominio, añádelo a esa variable y reinicia los microservicios.

### 5. Rechazo al subir comprobantes o fotos de carnet
- Los archivos se guardan fuera de `wwwroot` en `backend/Sportify.Api/App_Data/comprobantes/`.
- El tamaño máximo permitido es **5 MB** y solo se aceptan formatos reales **`.pdf`, `.jpg`, `.jpeg` o `.png`** (se valida tanto extensión como firma binaria del archivo).
