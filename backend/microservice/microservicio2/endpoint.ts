import { createReportsServer } from './server.js';

const PORT = Number(process.env.MS2_PORT || 5102);

createReportsServer().listen(PORT, () => {
  console.log(`[MS2-REPORTS] Microservicio de Reportes Analíticos activo en http://localhost:${PORT}`);
});
