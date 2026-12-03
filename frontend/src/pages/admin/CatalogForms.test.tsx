import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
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
  setLocationStatus: vi.fn<(...args: unknown[]) => Promise<unknown>>(async () => true),
  deleteLocation: vi.fn(async () => true),
  downloadReport: vi.fn(),
};
const sedeBase = {
  direccion: 'Calle 100', ciudad: 'Bogotá', telefono: '', usuariosActivos: 0, empleados: 0,
  usuariosVinculados: 0, entrenamientosVinculados: 0, esModalidadOficial: false,
};
const confirmar = async (titulo: string, boton: string) => {
  const dialogo = await screen.findByRole('alertdialog', { name: titulo });
  fireEvent.click(within(dialogo).getByRole('button', { name: boton }));
};
const plans = {
  plans: [] as object[],
  loading: false,
  error: null,
  formError: null,
  clearFormError: vi.fn(),
  createPlan: vi.fn(async () => true),
  updatePlan: vi.fn(),
  setPlanStatus: vi.fn(async () => true),
  deletePlan: vi.fn(async () => true),
};
const planBase = { descripcion: 'Acceso al club', precioCOP: 50000, duracionDias: 30, membresiasVinculadas: 0 };

vi.mock('../../viewmodels/useLocationsViewModel', () => ({ useLocationsViewModel: () => locations }));
vi.mock('../../viewmodels/usePlansViewModel', () => ({ usePlansViewModel: () => plans }));
vi.mock('react-hot-toast', () => ({ default: { success: vi.fn(), error: vi.fn() } }));

const escribir = (etiqueta: string, value: string) =>
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { value } });
const atributos = (etiqueta: string, ...nombres: string[]) =>
  Object.fromEntries(nombres.map((n) => [n, screen.getByLabelText(etiqueta).getAttribute(n)]));

describe('formularios de sedes y planes', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    plans.plans = [];
  });

  it('cada campo de la sede tiene su etiqueta y los límites del servidor', async () => {
    render(<LocationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Nueva Sede' }));

    const dialogo = screen.getByRole('dialog', { name: 'Nueva Sede' });
    expect(dialogo.tagName).toBe('DIALOG');
    expect(screen.getByLabelText('Nombre de la Sede')).toHaveAttribute('autofocus');
    expect(within(dialogo).getByRole('button', { name: 'Cerrar formulario de sede' })).toBeInTheDocument();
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

  it('ESCUELA y CLUB no se eliminan, se desactivan con doble confirmación indicando traslado y se reactivan directo', async () => {
    locations.locations = [
      { ...sedeBase, id: 1, nombre: 'ESCUELA', activo: true, esModalidadOficial: true, deportistasVinculados: 6 },
      { ...sedeBase, id: 2, nombre: 'CLUB', activo: true, esModalidadOficial: true, deportistasVinculados: 4 },
      { ...sedeBase, id: 3, nombre: 'Sede Norte', activo: true },
    ];
    locations.setLocationStatus.mockResolvedValueOnce({
      id: 1,
      nombre: 'ESCUELA',
      activo: false,
      deportistasTrasladados: 6,
      sedeDestinoId: 2,
      sedeDestinoNombre: 'CLUB',
    });
    render(<LocationsPage />);

    expect(screen.queryByRole('button', { name: 'Eliminar sede ESCUELA' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Eliminar sede CLUB' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Eliminar sede Sede Norte' })).not.toHaveAttribute('aria-disabled');

    // Doble confirmación al desactivar ESCUELA
    fireEvent.click(screen.getByRole('button', { name: 'Desactivar sede ESCUELA' }));
    const paso1 = await screen.findByRole('alertdialog', { name: 'Desactivar modalidad oficial ESCUELA' });
    expect(paso1).toHaveAccessibleDescription(/pasarán automáticamente a CLUB/);
    fireEvent.click(within(paso1).getByRole('button', { name: 'Continuar' }));

    const paso2 = await screen.findByRole('alertdialog', { name: 'Confirmar traslado desde ESCUELA' });
    expect(paso2).toHaveAccessibleDescription(/6 deportistas pasarán automáticamente a CLUB/);
    expect(locations.setLocationStatus).not.toHaveBeenCalled();

    fireEvent.click(within(paso2).getByRole('button', { name: 'Sí, desactivar y trasladar' }));
    await waitFor(() => expect(locations.setLocationStatus).toHaveBeenCalledWith(1, false));

    fireEvent.click(screen.getByRole('button', { name: 'Editar sede CLUB' }));
    expect(screen.getByRole('dialog', { name: 'Editar Sede' })).toBeInTheDocument();
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
    expect(screen.getByText(/se cambia desde los botones Activar o Desactivar/)).toBeInTheDocument();
    locations.locations = [];
  });

  it('no deja desactivar la última sede oficial activa y permite reactivar directo la inactiva', async () => {
    locations.locations = [
      { ...sedeBase, id: 1, nombre: 'ESCUELA', activo: false, esModalidadOficial: true, deportistasVinculados: 0 },
      { ...sedeBase, id: 2, nombre: 'CLUB', activo: true, esModalidadOficial: true, deportistasVinculados: 10 },
    ];
    render(<LocationsPage />);

    const desactivarClub = screen.getByRole('button', { name: 'Desactivar sede CLUB' });
    expect(desactivarClub).toHaveAttribute('aria-disabled', 'true');
    expect(desactivarClub).toHaveAccessibleDescription(/última sede oficial activa/i);
    fireEvent.click(desactivarClub);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(locations.setLocationStatus).not.toHaveBeenCalled();

    // Activar ESCUELA es directo sin confirmación modal
    fireEvent.click(screen.getByRole('button', { name: 'Activar sede ESCUELA' }));
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    await waitFor(() => expect(locations.setLocationStatus).toHaveBeenCalledWith(1, true));
    locations.locations = [];
  });

  it('una sede se desactiva, se activa y se elimina, cada una con su confirmación', async () => {
    locations.locations = [
      { ...sedeBase, id: 3, nombre: 'Sede Norte', activo: true },
      { ...sedeBase, id: 4, nombre: 'Sede Sur', activo: false },
    ];
    render(<LocationsPage />);
    expect(screen.getByRole('button', { name: 'Activar sede Sede Sur' })).toHaveTextContent('Activar');

    fireEvent.click(screen.getByRole('button', { name: 'Desactivar sede Sede Norte' }));
    await confirmar('Desactivar sede', 'Desactivar');
    await waitFor(() => expect(locations.setLocationStatus).toHaveBeenCalledWith(3, false));

    fireEvent.click(screen.getByRole('button', { name: 'Activar sede Sede Sur' }));
    await confirmar('Activar sede', 'Activar');
    await waitFor(() => expect(locations.setLocationStatus).toHaveBeenCalledWith(4, true));

    fireEvent.click(screen.getByRole('button', { name: 'Eliminar sede Sede Norte' }));
    await confirmar('Eliminar sede permanentemente', 'Sí, eliminar');
    await waitFor(() => expect(locations.deleteLocation).toHaveBeenCalledWith(3));
    // La tarjeta se va con el botón: el foco no se pierde, queda en el título de la página
    await waitFor(() =>
      expect(screen.getByRole('heading', { level: 1, name: /Modalidades y Sedes/ })).toHaveFocus(),
    );
    locations.locations = [];
  });

  it('una sede con historial no se puede eliminar y el botón dice por qué', async () => {
    locations.locations = [
      { ...sedeBase, id: 5, nombre: 'Sede Vieja', activo: false, usuariosVinculados: 2, entrenamientosVinculados: 1 },
    ];
    render(<LocationsPage />);
    const eliminar = screen.getByRole('button', { name: 'Eliminar sede Sede Vieja' });

    expect(eliminar).toHaveAttribute('aria-disabled', 'true');
    expect(eliminar).toHaveAccessibleDescription(
      'Tiene 2 usuario(s) y 1 entrenamiento(s) en su historial: no se puede eliminar, solo desactivar.',
    );
    fireEvent.click(eliminar);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(locations.deleteLocation).not.toHaveBeenCalled();
    locations.locations = [];
  });

  it('cada campo del plan tiene su etiqueta y los límites del servidor', async () => {
    render(<PlansPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Plan' }));

    const dialogo = screen.getByRole('dialog', { name: 'Nuevo Plan de Membresía' });
    expect(dialogo.tagName).toBe('DIALOG');
    expect(screen.getByLabelText('Nombre del Plan')).toHaveAttribute('autofocus');
    expect(within(dialogo).getByRole('button', { name: 'Cerrar formulario de plan' })).toBeInTheDocument();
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

  it('un plan se desactiva, se activa y se elimina, cada una con su confirmación', async () => {
    plans.plans = [
      { ...planBase, id: 1, nombre: 'Plan Básico', activo: true },
      { ...planBase, id: 2, nombre: 'Plan Premium', activo: true },
      { ...planBase, id: 3, nombre: 'Plan Viejo', activo: false },
    ];
    render(<PlansPage />);
    expect(screen.getByRole('button', { name: 'Activar plan Plan Viejo' })).toHaveTextContent('Activar');

    fireEvent.click(screen.getByRole('button', { name: 'Desactivar plan Plan Básico' }));
    await confirmar('Desactivar plan', 'Desactivar');
    await waitFor(() => expect(plans.setPlanStatus).toHaveBeenCalledWith(1, false));

    fireEvent.click(screen.getByRole('button', { name: 'Activar plan Plan Viejo' }));
    await confirmar('Activar plan', 'Activar');
    await waitFor(() => expect(plans.setPlanStatus).toHaveBeenCalledWith(3, true));

    fireEvent.click(screen.getByRole('button', { name: 'Eliminar plan Plan Premium' }));
    await confirmar('Eliminar plan permanentemente', 'Sí, eliminar');
    await waitFor(() => expect(plans.deletePlan).toHaveBeenCalledWith(2));
    // La tarjeta se va con el botón: el foco no se pierde, queda en el título de la página
    await waitFor(() =>
      expect(screen.getByRole('heading', { level: 1, name: 'Planes de Membresía' })).toHaveFocus(),
    );
  });

  it('un plan con membresías no se puede eliminar y el botón dice por qué', async () => {
    plans.plans = [
      { ...planBase, id: 1, nombre: 'Plan Básico', activo: true },
      { ...planBase, id: 2, nombre: 'Plan Premium', activo: true, membresiasVinculadas: 4 },
    ];
    render(<PlansPage />);
    const eliminar = screen.getByRole('button', { name: 'Eliminar plan Plan Premium' });

    expect(eliminar).toHaveAttribute('aria-disabled', 'true');
    expect(eliminar).toHaveAccessibleDescription('Lo usan 4 membresía(s): no se puede eliminar, solo desactivar.');
    fireEvent.click(eliminar);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(plans.deletePlan).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Desactivar plan Plan Premium' })).not.toHaveAttribute('aria-disabled');

    // Al editarlo se aclara que el cambio solo aplica a membresías nuevas (condiciones pactadas hacia adelante)
    fireEvent.click(screen.getByRole('button', { name: 'Editar plan Plan Premium' }));
    expect(screen.getByLabelText('Precio (COP)')).toHaveAccessibleDescription(
      'Lo usan 4 membresía(s): cambiar precio o duración solo aplicará a las nuevas membresías que se asignen con este plan; las existentes conservan sus condiciones pactadas.',
    );
  });

  it('el único plan activo no se puede desactivar ni eliminar, y se dice por qué', async () => {
    plans.plans = [
      { ...planBase, id: 1, nombre: 'Plan Básico', activo: true },
      { ...planBase, id: 2, nombre: 'Plan Premium', activo: false, membresiasVinculadas: 3 },
    ];
    render(<PlansPage />);
    const motivo = 'Es el único plan activo: active o cree otro antes de desactivarlo o eliminarlo.';
    const desactivar = screen.getByRole('button', { name: 'Desactivar plan Plan Básico' });
    const eliminar = screen.getByRole('button', { name: 'Eliminar plan Plan Básico' });

    for (const boton of [desactivar, eliminar]) {
      expect(boton).toHaveAttribute('aria-disabled', 'true');
      expect(boton).toHaveAccessibleDescription(motivo);
      fireEvent.click(boton);
    }
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Activar plan Plan Premium' })).not.toHaveAttribute('aria-disabled');

    fireEvent.click(screen.getByRole('button', { name: 'Editar plan Plan Básico' }));
    expect(screen.getByRole('dialog', { name: 'Editar Plan' })).toBeInTheDocument();
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
    expect(screen.getByText(/Es el único plan activo, así que sigue habilitado/)).toBeInTheDocument();
  });

  it('si el único plan activo tiene membresías, cada botón da su propio motivo', () => {
    plans.plans = [{ ...planBase, id: 1, nombre: 'Plan Básico', activo: true, membresiasVinculadas: 5 }];
    render(<PlansPage />);

    expect(screen.getByRole('button', { name: 'Desactivar plan Plan Básico' })).toHaveAccessibleDescription(
      'Es el único plan activo: active o cree otro antes de desactivarlo.',
    );
    expect(screen.getByRole('button', { name: 'Eliminar plan Plan Básico' })).toHaveAccessibleDescription(
      'Lo usan 5 membresía(s): no se puede eliminar, solo desactivar.',
    );
  });

  it('sin ningún plan activo se avisa y ninguno se puede eliminar hasta activar uno', () => {
    plans.plans = [{ ...planBase, id: 3, nombre: 'Plan Viejo', activo: false }];
    render(<PlansPage />);
    const eliminar = screen.getByRole('button', { name: 'Eliminar plan Plan Viejo' });

    expect(eliminar).toHaveAttribute('aria-disabled', 'true');
    expect(eliminar).toHaveAccessibleDescription(/No hay ningún plan activo, así que no se pueden asignar membresías nuevas/);
    fireEvent.click(eliminar);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Activar plan Plan Viejo' })).not.toHaveAttribute('aria-disabled');
  });
});
