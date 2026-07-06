import { render } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import type { ReactElement } from "react";
import { AppRoutes } from "../app/router";
import { AuthProvider } from "../state/AuthContext";
import { AccountStatus, type CurrentUser, type Role } from "../types/domain";

function makeTestUser(role: Role): CurrentUser {
  return {
    id: `${role.slice(0, 3).toUpperCase()}-TEST`,
    displayName: role,
    email: `${role.toLowerCase()}@example.com`,
    role,
    status: AccountStatus.Active,
  };
}

export function renderAppAt(path: string, role?: Role) {
  window.localStorage.clear();
  return render(
    <AuthProvider initialUser={role ? makeTestUser(role) : null}>
      <MemoryRouter initialEntries={[path]}>
        <AppRoutes />
      </MemoryRouter>
    </AuthProvider>,
  );
}

export function renderWithAuth(ui: ReactElement, role?: Role) {
  window.localStorage.clear();
  return render(
    <AuthProvider initialUser={role ? makeTestUser(role) : null}>
      <MemoryRouter>{ui}</MemoryRouter>
    </AuthProvider>,
  );
}
