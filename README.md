# Sportify Club Manager

Plataforma web para gestionar un club deportivo: deportistas, membresías y pagos, entrenamientos y asistencia, competencias y carnets con código QR. Proyecto académico.

![Frontend](https://img.shields.io/badge/Frontend-React%2019%20%2B%20TypeScript-61DAFB)
![Backend](https://img.shields.io/badge/Backend-ASP.NET%20Core%20.NET%2010-512BD4)
![Base de datos](https://img.shields.io/badge/BD-MySQL%208-4479A1)

## Equipo

| Integrante | Rol |
| :-- | :-- |
| Duban | Backend (ASP.NET Core, C#, MySQL) |
| Carlos Andrés | Frontend (React, TypeScript) y QA |

## Qué hace cada rol

| Rol | Funciones |
| :-- | :-- |
| ADMIN | Usuarios, sedes (Escuela y Club), planes de membresía, membresías, competencias, bitácora de auditoría, tableros y reportes |
| CONTADOR | Revisa comprobantes, aprueba o rechaza pagos, registra pagos en oficina, aplica el saldo a favor y consulta los reportes de ingresos |
| ENTRENADOR | Programa entrenamientos, toma asistencia, convoca a competencias y registra evaluaciones |
| MIEMBRO | Consulta su membresía y lo que debe, reporta mensualidades y abonos con comprobante, y ve su carnet con QR, sus entrenamientos y sus competencias |

El detalle de cada permiso está en la [matriz de permisos](docs/arquitectura/matriz_permisos.md).

## Reglas principales del cobro

- La mensualidad se paga mes vencido: la cuota de un periodo vence el día 15 después de que termina.
- Los montos se manejan en pesos enteros.
- Lo que se pague de más queda como saldo a favor del miembro.
- Al cancelar una membresía, la deuda se congela. Si el deportista se accidenta a mitad de mes, solo se cobran los días entrenados de ese mes.

Todas las reglas están en [reglas de negocio](docs/requisitos/reglas_negocio.md).

## Arquitectura

```text
Navegador: React 19 + TypeScript + Tailwind (patrón MVVM)
   │                                  │
   │ REST + JSON                      │ sesión y reportes
   ▼                                  ▼
API ASP.NET Core (.NET 10)       Microservicios Node + TypeScript
  Api → Application → Domain       ms1 :5101  validación de JWT y sesiones
  Infrastructure (EF Core 10)      ms2 :5102  agregación de reportes
   │                                  │
   ▼                                  │ consultan la API
MySQL 8  ◄────────────────────────────┘
```

## Tecnologías

| Parte | Tecnologías |
| :-- | :-- |
| Frontend | React 19, TypeScript 5, Vite 6, Tailwind CSS 3, React Router 7, Axios, React Hook Form, Zod 4, Recharts, Vitest |
| API | .NET 10, ASP.NET Core, Entity Framework Core 10 con MySql.EntityFrameworkCore, JWT Bearer, QuestPDF, OpenAPI con Scalar, xUnit y Moq |
| Microservicios | Node 22, TypeScript, tsx, Zod, `node:test` |
| Base de datos | MySQL 8 (XAMPP en local, `mysql:8.4` en Docker) |

## Estructura del repositorio

```text
backend/
  Sportify.Api/              controladores, configuración y arranque
  Sportify.Application/      servicios, DTO y seguridad de la aplicación
  Sportify.Domain/           entidades, enumeraciones y reglas del dominio
  Sportify.Infrastructure/   EF Core, migraciones, repositorios, reportes y archivos
  Sportify.Tests/            pruebas xUnit
  microservice/              ms1 (microservicio1) y ms2 (microservicio2)
frontend/                    aplicación React + Vite
database/scripts/            scripts SQL de la base
docs/                        instalación, permisos, reglas de negocio y diagrama ER
scripts/                     auditoría de dependencias, respaldo de la base y tráfico de prueba
.github/workflows/           integración continua y publicación de versiones
PLAN_IMPLEMENTACION_SPORTIFY.md   historia y estado del proyecto (Sección L: estado actual)
```

## Puesta en marcha local

Requisitos: .NET SDK 10, Node.js 22.12 o superior y MySQL o MariaDB en el puerto 3306 (por ejemplo, XAMPP).

```bash
# 1. API en http://localhost:5000. Al arrancar crea la base sportify_db,
#    aplica las migraciones y siembra los datos iniciales.
npm run api:start

# 2. Microservicios en 5101 y 5102
npm run ms:install
npm run ms:start

# 3. Frontend en http://localhost:5173
cd frontend
npm ci
npm run dev
```

- En desarrollo la API usa las llaves de `appsettings.Development.json`. Son públicas y la API las rechaza fuera de `Development`.
- El frontend apunta a `http://localhost:5000`. Para otra dirección, copie `frontend/.env.example` a `frontend/.env.local` y ajuste `VITE_API_URL`.
- En desarrollo, la documentación de la API está en `http://localhost:5000/scalar/v1`.
- La base trae una cuenta de prueba por rol; están en la [guía de instalación](docs/arquitectura/guia_instalacion.md). Cambie sus contraseñas antes de usar el sistema con datos reales.

## Pruebas

```bash
dotnet test backend/Sportify.slnx          # API
npm --prefix frontend test                 # frontend (Vitest)
npm --prefix frontend run lint
npm --prefix backend/microservice test     # microservicios
```

Al 2 de diciembre de 2026 hay 1.091 pruebas: 674 de la API, 373 del frontend y 44 de los microservicios. GitHub Actions (`ci.yml`) las ejecuta en cada push y en cada pull request, junto con la comprobación de tipos, el lint y el build.

## Docker

`docker-compose.yml` levanta la base, la API, los dos microservicios y el frontend servido con nginx. Las imágenes todavía no se han construido con esta configuración.

```bash
cp .env.example .env
# Complete en .env MYSQL_ROOT_PASSWORD, JWT_SECRET y SPORTIFY_AES_MASTER_KEY.
# Genere un valor distinto para cada llave con:
openssl rand -base64 48

docker compose config --quiet && echo "compose OK"
docker compose up -d --build
docker compose ps          # db, api, ms1 y ms2 deben quedar "healthy"
curl -s http://localhost:8080/api/health
```

| Servicio | Puerto en el equipo |
| :-- | :-- |
| Frontend (`web`) | `WEB_PORT`, 8081 |
| API (`api`) | `API_PORT`, 8080 |
| Microservicio 1 (`ms1`) | `MS1_PORT`, 5101 |
| Microservicio 2 (`ms2`) | `MS2_PORT`, 5102 |
| MySQL (`db`) | `DB_PORT`, 3308 en `.env.example` |

La API y el microservicio 1 no arrancan si `JWT_SECRET` o `SPORTIFY_AES_MASTER_KEY` faltan, tienen menos de 32 caracteres o conservan el valor de ejemplo. `SPORTIFY_AES_MASTER_KEY` cifra datos de la base: si se cambia después de guardar datos, esos datos ya no se pueden leer.

## Despliegue

- `render.yaml` describe los servicios `sportify-api` y `sportify-web` para Render (Blueprint). Render genera `JwtSettings__Secret` y `EncryptionSettings__MasterKey`. En el panel se piden la cadena de conexión, el origen permitido para CORS y `VITE_API_URL`.
- Guarde una copia de la llave `EncryptionSettings__MasterKey` que genere Render: si se pierde o cambia, los datos cifrados ya no se pueden leer.
- Al publicar una etiqueta `vX.Y.Z`, `release.yml` corre las pruebas y publica las imágenes de la API y del frontend en GitHub Container Registry. Luego crea la versión en GitHub y despliega en Render, si existen los secretos `RENDER_DEPLOY_HOOK_API` y `RENDER_DEPLOY_HOOK_WEB`.

## Seguridad

- Sesión con JWT de 60 minutos que se renueva con la actividad, hasta un máximo de 12 horas.
- Token anti-CSRF obligatorio en las peticiones que cambian datos.
- Contraseñas con hash y datos sensibles cifrados con AES-256.
- El inicio de sesión no revela qué correos existen y limita los intentos.
- Los comprobantes de pago solo se descargan por un endpoint autenticado.
- Fuera de `Development` la API no arranca con las llaves públicas de desarrollo.

## Documentación

- [Guía de instalación](docs/arquitectura/guia_instalacion.md)
- [Matriz de permisos](docs/arquitectura/matriz_permisos.md)
- [Reglas de negocio](docs/requisitos/reglas_negocio.md)
- [Diagrama entidad-relación](docs/base-datos/erd.md)
- [Plan de implementación](PLAN_IMPLEMENTACION_SPORTIFY.md)
