const CPF_LENGTH = 11;

export function cpfDigits(value: string): string {
  return value.replace(/\D/g, "");
}

// Same rule as Domain/ValueObjects/Cpf.cs: 11 digits or the full mask 000.000.000-00,
// not all digits equal, and both check digits correct.
export function isValidCpf(value: string): boolean {
  if (!/^\d{11}$/.test(value) && !/^\d{3}\.\d{3}\.\d{3}-\d{2}$/.test(value)) {
    return false;
  }

  const digits = cpfDigits(value);
  if (/^(\d)\1+$/.test(digits)) {
    return false;
  }

  return Number(digits[9]) === checkDigit(digits, 9) && Number(digits[10]) === checkDigit(digits, 10);
}

export function formatCpf(value: string): string {
  const digits = cpfDigits(value);
  return digits.length === CPF_LENGTH ? digits.replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, "$1.$2.$3-$4") : value;
}

// Keeps only the digits, up to 11, and adds the punctuation as they are typed: 123.4, 123.456.7, 123.456.789-0.
export function maskCpf(value: string): string {
  const digits = cpfDigits(value).slice(0, CPF_LENGTH);
  const groups = [digits.slice(0, 3), digits.slice(3, 6), digits.slice(6, 9)].filter(Boolean).join(".");
  return digits.length > 9 ? `${groups}-${digits.slice(9)}` : groups;
}

function checkDigit(digits: string, length: number): number {
  let sum = 0;
  for (let index = 0; index < length; index++) {
    sum += Number(digits[index]) * (length + 1 - index);
  }

  const remainder = sum % 11;
  return remainder < 2 ? 0 : 11 - remainder;
}
