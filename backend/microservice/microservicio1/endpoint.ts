import { createAuthServer } from './server.js';

const PORT = Number(process.env.MS1_PORT || 5101);

createAuthServer().listen(PORT, () => {
  console.log(`[MS1-AUTH] Microservicio de Autenticación y Control de Sesiones activo en http://localhost:${PORT}`);
});
