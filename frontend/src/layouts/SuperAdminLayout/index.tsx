import { Building2, CreditCard, BookOpen, ShieldCheck } from 'lucide-react';
import EnterpriseErpLayout, { type ErpNavItem } from '../EnterpriseErpLayout';

const SUPERADMIN_NAV_ITEMS: ErpNavItem[] = [
  {
    label: 'Clubes y Cascada',
    to: '/superadmin?tab=clubs',
    icon: Building2,
    section: 'GOBIERNO SAAS CLOUD',
  },
  {
    label: 'Licencias y Cobros',
    to: '/superadmin?tab=licenses',
    icon: CreditCard,
    section: 'GOBIERNO SAAS CLOUD',
  },
  {
    label: 'Guía Comercial SaaS',
    to: '/superadmin?tab=guide',
    icon: BookOpen,
    section: 'GOBIERNO SAAS CLOUD',
  },
  {
    label: 'Bitácora Plataforma',
    to: '/superadmin/audit-logs',
    icon: ShieldCheck,
    section: 'AUDITORÍA GLOBAL',
  },
];

export default function SuperAdminLayout() {
  return (
    <EnterpriseErpLayout
      roleTitle="SuperAdmin Cloud"
      roleSubtitle="Gobierno Multi-Club, Licencias SaaS y Soporte Operativo"
      roleAccentLabel="SUPERADMIN"
      navItems={SUPERADMIN_NAV_ITEMS}
      hideClubAlerts
    />
  );
}
