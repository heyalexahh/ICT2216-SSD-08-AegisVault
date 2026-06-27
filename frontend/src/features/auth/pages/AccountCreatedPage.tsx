import { Check } from "lucide-react";
import { Link } from "react-router-dom";
import { RegistrationProgress } from "../../../components/auth/RegistrationProgress";
import { AuthLayout } from "../../../layouts/AuthLayout";

export function AccountCreatedPage() {
  return (
    <AuthLayout>
      <RegistrationProgress currentStep={4} />
      <div className="center">
        <div className="success-icon" aria-hidden="true">
          <Check size={38} />
        </div>
        <h1>Account created!</h1>
        <p className="muted">Your AegisVault account is ready. Sign in with your credentials to get started.</p>
        <Link className="primary-button" style={{ display: "grid", placeItems: "center", marginTop: 28 }} to="/login">
          Continue to Sign In
        </Link>
      </div>
    </AuthLayout>
  );
}
