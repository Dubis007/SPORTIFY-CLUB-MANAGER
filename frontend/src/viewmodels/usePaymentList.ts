import { useCallback, useEffect, useRef, useState } from 'react';
import { paymentService, type PaymentFilters } from '../services/api/paymentService';
import type { Payment } from '../models';
import { serverReason } from '../utils/apiError';

const DEFAULT_PAGE_SIZE = 10;

/** Listado paginado de pagos de administración y contabilidad. Los filtros van al servidor. */
export const usePaymentList = () => {
  const [payments, setPayments] = useState<Payment[]>([]);
  const [filters, setFilters] = useState<PaymentFilters>({});
  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [totalPages, setTotalPages] = useState<number>(0);
  const [loading, setLoading] = useState<boolean>(false);
  /** Solo la primera carga reemplaza la pantalla: al filtrar se conserva el formulario con lo escrito y el foco. */
  const [loaded, setLoaded] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState<boolean>(false);
  const busy = useRef(false);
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

  /** Un doble clic envía dos veces antes de que el botón se desactive, y cada ingreso manual nace aprobado. */
  const runOnce = async <T,>(action: () => Promise<T>): Promise<T | null> => {
    if (busy.current) return null;
    busy.current = true;
    setSaving(true);
    try {
      return await action();
    } finally {
      busy.current = false;
      setSaving(false);
    }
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
