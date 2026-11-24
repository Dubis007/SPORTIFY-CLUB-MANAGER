import { useMemo } from 'react';
import { encode } from 'uqr';
import { buildCarnetVerifyUrl, qrModulesToPath } from '../../utils/carnetQr';

interface CarnetQrCodeProps {
  qrToken: string;
  holderName: string;
  size?: number;
}

/**
 * Código QR real (ISO/IEC 18004) con la URL de verificación del carnet. Antes se dibujaba una matriz fija de
 * 11×11 derivada del token que ningún lector podía escanear. El nombre accesible no incluye el token.
 */
export default function CarnetQrCode({ qrToken, holderName, size = 148 }: CarnetQrCodeProps) {
  const qr = useMemo(
    // Margen de 4 módulos: el que pide la norma para que los lectores separen el código del fondo
    () => encode(buildCarnetVerifyUrl(qrToken), { ecc: 'M', border: 4 }),
    [qrToken]
  );

  return (
    <svg
      data-testid="carnet-qr"
      viewBox={`0 0 ${qr.size} ${qr.size}`}
      width={size}
      height={size}
      role="img"
      aria-label={`Código QR para verificar el carnet de ${holderName}`}
      shapeRendering="crispEdges"
      className="rounded-lg bg-white shadow-inner"
    >
      <rect width={qr.size} height={qr.size} fill="#ffffff" />
      <path d={qrModulesToPath(qr.data)} fill="#0f172a" />
    </svg>
  );
}
