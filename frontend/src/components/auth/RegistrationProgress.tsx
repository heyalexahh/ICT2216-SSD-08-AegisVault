import { Check } from "lucide-react";

const steps = ["Account", "2FA Setup", "Backup Codes", "Complete"];

export function RegistrationProgress({ currentStep }: { currentStep: number }) {
  return (
    <div className="progress" aria-label={`Registration step ${currentStep} of 4`}>
      {steps.map((step, index) => {
        const stepNumber = index + 1;
        const done = stepNumber < currentStep;
        const active = stepNumber === currentStep;
        return (
          <div key={step} className="progress-step-wrap" style={{ display: "contents" }}>
            <span className={`progress-step ${done ? "done" : ""} ${active ? "active" : ""}`}>
              <span className="step-dot">{done ? <Check size={15} aria-label="Completed" /> : stepNumber}</span>
              {step}
            </span>
            {index < steps.length - 1 && <span className="progress-line" aria-hidden="true" />}
          </div>
        );
      })}
    </div>
  );
}
