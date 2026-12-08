import { NavLink, Outlet } from 'react-router-dom';
import { useHealth } from '../hooks/useHealth';

const navItems = [
  { to: '/setup', label: 'Setup' },
  { to: '/admission', label: 'Admission' },
  { to: '/students', label: 'Students' },
  { to: '/collections', label: 'Daily Collection' },
];

export function AppLayout() {
  const { data: health, isLoading, isError } = useHealth();

  return (
    <div className="min-h-screen flex flex-col bg-slate-50 text-slate-900">
      <header className="bg-white border-b border-slate-200 shadow-sm">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-3 flex flex-col gap-3 md:flex-row md:items-center md:justify-between">
          <div className="flex flex-wrap items-center gap-6">
            <span className="text-lg font-bold tracking-tight text-slate-900">
              Student Fee &amp; Due Ledger
            </span>
            <nav className="flex flex-wrap items-center gap-1" aria-label="Primary Navigation">
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  className={({ isActive }) =>
                    `px-3 py-1.5 rounded-md text-sm font-medium transition-colors ${
                      isActive
                        ? 'bg-slate-900 text-white'
                        : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                    }`
                  }
                >
                  {item.label}
                </NavLink>
              ))}
            </nav>
          </div>

          <div className="flex flex-wrap items-center gap-4 text-sm">
            <div className="flex items-center gap-2">
              <label htmlFor="global-branch-select" className="font-medium text-slate-700">
                Cashier Branch:
              </label>
              <select
                id="global-branch-select"
                disabled
                className="rounded-md border border-slate-300 bg-slate-100 px-2.5 py-1.5 text-sm text-slate-600"
                defaultValue=""
              >
                <option value="">Branches load in API phase</option>
              </select>
            </div>

            <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
              Asia/Dhaka (UTC+6)
            </span>

            <span
              className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-medium ${
                isLoading
                  ? 'bg-slate-100 text-slate-600'
                  : isError
                    ? 'bg-red-50 text-red-700 border border-red-200'
                    : health?.status === 'Healthy'
                      ? 'bg-emerald-50 text-emerald-700 border border-emerald-200'
                      : 'bg-amber-50 text-amber-700 border border-amber-200'
              }`}
            >
              API: {isLoading ? 'Checking...' : isError ? 'Unavailable' : health?.status ?? 'Unknown'}
            </span>
          </div>
        </div>
      </header>

      <main className="flex-1 max-w-7xl w-full mx-auto px-4 sm:px-6 lg:px-8 py-6">
        <Outlet />
      </main>
    </div>
  );
}
