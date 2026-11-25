import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import LocationsPage from './LocationsPage';
import PlansPage from './PlansPage';

const locations = {
  locations: [] as object[],
  loading: false,
  error: null,
  formError: null,
  clearFormError: vi.fn(),
  createLocation: vi.fn(async () => true),
  updateLocation: vi.fn(),
  deleteLocation: vi.fn(),
  downloadReport: vi.fn(),
};
const plans = {
  plans: [],
  loading: false,
  error: null,
  formError: null,
  clearFormError: vi.fn(),
  createPlan: vi.fn(async () => true),
  updatePlan: vi.fn(),
  deletePlan: vi.fn(),
};

vi.mock('../../viewmodels/useLocationsViewModel', () => ({ useLocationsViewModel: () => locations }));
vi.mock('../../viewmodels/usePlansViewModel', () => ({ usePlansViewModel: () => plans }));
vi.mock('react-hot-toast', () => ({ default: { success: vi.fn(), error: vi.fn() } }));

const escribir = (etiqueta: string, value: string) =>
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { value } });
const atributos = (etiqueta: string, ...nombres: string[]) =>
  Object.fromEntries(nombres.map((n) => [n, screen.getByLabelText(etiqueta).getAttribute(n)]));

describe('formularios de sedes y planes', () => {
  beforeEach(() => vi.clearAllMocks());

  it('cada campo de la sede tiene su etiqueta y los límites del servidor', async () => {
    render(<LocationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Nueva Sede' }));

    expect(atributos('Nombre de la Sede', 'maxlength', 'required')).toEqual({ maxlength: '150', required: '' });
    expect(atributos('Ciudad', 'maxlength', 'required')).toEqual({ maxlength: '100', required: '' });
    expect(atributos('Teléfono', 'maxlength', 'type', 'required')).toEqual({ maxlength: '30', type: 'tel', required: null });
    expect(atributos('Dirección', 'maxlength', 'required')).toEqual({ maxlength: '150', required: '' });

    escribir('Nombre de la Sede', 'Sede Norte');
    escribir('Ciudad', 'Bogotá');
    escribir('Teléfono', '3001234567');
    escribir('Dirección', 'Calle 100');
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sede' }));

    expect(locations.createLocation).toHaveBeenCalledWith({
      nombre: 'Sede Norte', ciudad: 'Bogotá', telefono: '3001234567', direccion: 'Calle 100', activo: true,
    });
  });

  it('las modalidades oficiales no se pueden desactivar', async () => {
    const sede = { direccion: 'Calle 100', ciudad: 'Bogotá', telefono: '', usuariosActivos: 0, empleados: 0 };
    locations.locations = [
      { ...sede, id: 2, nombre: 'CLUB', activo: true, esModalidadOficial: true },
      { ...sede, id: 3, nombre: 'Sede Norte', activo: true, esModalidadOficial: false },
    ];
    render(<LocationsPage />);
    expect(screen.queryByRole('button', { name: 'Desactivar sede CLUB' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Desactivar sede Sede Norte' })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Editar sede CLUB' }));
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
    expect(screen.getByText(/modalidad oficial del club: siempre está habilitada/)).toBeInTheDocument();
    locations.locations = [];
  });

  it('cada campo del plan tiene su etiqueta y los límites del servidor', async () => {
    render(<PlansPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Plan' }));

    expect(atributos('Nombre del Plan', 'maxlength')).toEqual({ maxlength: '100' });
    expect(atributos('Precio (COP)', 'min', 'max')).toEqual({ min: '1000', max: '999999999' });
    expect(atributos('Duración (Días)', 'min', 'max')).toEqual({ min: '1', max: '3650' });
    expect(atributos('Beneficios incluidos', 'maxlength')).toEqual({ maxlength: '500' });

    escribir('Nombre del Plan', 'Trimestral');
    escribir('Precio (COP)', '300000');
    escribir('Duración (Días)', '90');
    escribir('Beneficios incluidos', 'Todo');
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Plan' }));

    expect(plans.createPlan).toHaveBeenCalledWith({
      nombre: 'Trimestral', precioCOP: 300000, duracionDias: 90, descripcion: 'Todo', activo: true,
    });
  });
});
