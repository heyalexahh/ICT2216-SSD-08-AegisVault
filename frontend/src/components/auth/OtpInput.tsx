import { useRef } from "react";

export function OtpInput({
  value,
  onChange,
  disabled = false,
  label = "Verification code",
}: {
  value: string[];
  onChange: (next: string[]) => void;
  disabled?: boolean;
  label?: string;
}) {
  const inputsRef = useRef<Array<HTMLInputElement | null>>([]);

  function setDigit(index: number, rawValue: string) {
    const digit = rawValue.replace(/\D/g, "").slice(-1);
    onChange(value.map((item, itemIndex) => (itemIndex === index ? digit : item)));
    if (digit && index < value.length - 1) {
      inputsRef.current[index + 1]?.focus();
    }
  }

  function handlePaste(rawValue: string) {
    const digits = rawValue.replace(/\D/g, "").slice(0, value.length).split("");
    if (digits.length === 0) return;
    // eslint-disable-next-line security/detect-object-injection -- index is bounded to the six OTP fields
    onChange(value.map((_, index) => digits[index] ?? ""));
    inputsRef.current[Math.min(digits.length, value.length) - 1]?.focus();
  }

  return (
    <div className="totp-inputs" role="group" aria-label={label} onPaste={(event) => handlePaste(event.clipboardData.getData("text"))}>
      {value.map((digit, index) => (
        <input
          key={index}
          ref={(node) => {
            // eslint-disable-next-line security/detect-object-injection -- index is bounded to the six OTP fields
            inputsRef.current[index] = node;
          }}
          inputMode="numeric"
          autoComplete="one-time-code"
          aria-label={`Digit ${index + 1}`}
          value={digit}
          maxLength={1}
          disabled={disabled}
          onChange={(event) => setDigit(index, event.target.value)}
          onKeyDown={(event) => {
            // eslint-disable-next-line security/detect-object-injection -- index is bounded to the six OTP fields
            if (event.key === "Backspace" && !value[index] && index > 0) {
              inputsRef.current[index - 1]?.focus();
            }
          }}
        />
      ))}
    </div>
  );
}
