import { useCallback, useEffect, useRef, useState } from 'react';
import { paymentService, type PaymentFilters } from '../services/api/paymentService';
import type { Payment } from '../models';
import { serverReason } from '../utils/apiError';
import { useRunOnce } from './useRunOnce';

const DEFAULT_PAGE_SIZE = 10;
/** HU-CONT-01 CA-03: máximo 20 pagos por página. */
export const PAYMENT_PAGE_SIZES = [10, 20];

/** Listado paginado de pagos de administración y contabilidad. Los filtros van al servidor. */
export const usePaymentList = (initialFilters?: PaymentFilters) => {
  const [payments, setPayments] = useState<Payment[]>([]);
  const [filters, setFilters] = useState<PaymentFilters>(() => initialFilters ?? {});
  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [totalPages, setTotalPages] = useState<number>(0);
  const [loading, setLoading] = useState<boolean>(false);
  /** Solo la primera carga reemplaza la pantalla: al filtrar se conserva el formulario con lo escrito y el foco. */
  const [loaded, setLoaded] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  // Cada ingreso manual nace aprobado: dos envíos serían dos ingresos
  const { saving, runOnce } = useRunOnce();
  const lastRequest = useRef(0);

  const fetchPayments = useCallback(async () => {
    const request = ++lastRequest.current;
    setLoading(true);
    setError(null);
    try {
      const result = await paymentService.getAll(page, pageSize, filters);
      // Con dos filtros seguidos, la respuesta del primero puede llegar después
      if (request !== lastRequest.current) return;
      setPayments(result.items);
      setTotalCount(result.totalCount);
      setTotalPages(result.totalPages);
      // Al revisar el último pago de la última página, esa página deja de existir
      if (page > 1 && result.items.length === 0) setPage(Math.max(1, result.totalPages));
    } catch (err: unknown) {
      if (request === lastRequest.current) setError(serverReason(err) ?? 'No fue posible consultar los pagos.');
    } finally {
      if (request === lastRequest.current) {
        setLoading(false);
        setLoaded(true);
      }
    }
  }, [page, pageSize, filters]);

  useEffect(() => {
    fetchPayments();
  }, [fetchPayments]);

  const applyFilters = (next: PaymentFilters) => {
    setFilters(next);
    setPage(1);
  };

  const changePageSize = (size: number) => {
    setPageSize(size);
    setPage(1);
  };

  /** El pago revisado se queda a la vista con su estado nuevo aunque ya no cumpla el filtro. */
  const replacePayment = (updated: Payment) =>
    setPayments((prev) => prev.map((p) => (p.id === updated.id ? updated : p)));

  return {
    payments,
    filters,
    applyFilters,
    page,
    setPage,
    pageSize,
    changePageSize,
    totalCount,
    totalPages,
    loading,
    loaded,
    saving,
    runOnce,
    error,
    setError,
    fetchPayments,
    replacePayment,
  };
};
