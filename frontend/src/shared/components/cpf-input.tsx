"use client";

import { useState, type ComponentProps } from "react";
import { cpfDigits, maskCpf } from "@/shared/utils/cpf";

const MASKED_CPF_LENGTH = 14;

type CpfInputProps = Omit<ComponentProps<"input">, "type" | "value" | "defaultValue" | "onChange" | "maxLength"> & {
  defaultValue?: string;
};

// Accepts only digits and shows them with the mask 000.000.000-00 while the user types or pastes.
export function CpfInput({ defaultValue = "", ...props }: CpfInputProps) {
  const [value, setValue] = useState(() => maskCpf(defaultValue));

  return (
    <input
      {...props}
      type="text"
      inputMode="numeric"
      autoComplete="off"
      maxLength={MASKED_CPF_LENGTH}
      value={value}
      onChange={(event) => {
        const input = event.currentTarget;
        const typed = input.value;
        // The mask adds or removes punctuation, so the caret is restored by digit count, not by character index.
        const digitsBeforeCaret = cpfDigits(typed.slice(0, input.selectionStart ?? typed.length)).length;
        const masked = maskCpf(typed);
        setValue(masked);
        requestAnimationFrame(() => {
          const position = caretAfterDigit(masked, digitsBeforeCaret);
          input.setSelectionRange(position, position);
        });
      }}
    />
  );
}

function caretAfterDigit(masked: string, digitCount: number): number {
  let seen = 0;
  for (let index = 0; index < masked.length && seen < digitCount; index++) {
    if (/\d/.test(masked[index])) {
      seen++;
      if (seen === digitCount) {
        return index + 1;
      }
    }
  }

  return digitCount === 0 ? 0 : masked.length;
}
