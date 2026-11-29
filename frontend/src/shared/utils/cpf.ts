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

function checkDigit(digits: string, length: number): number {
  let sum = 0;
  for (let index = 0; index < length; index++) {
    sum += Number(digits[index]) * (length + 1 - index);
  }

  const remainder = sum % 11;
  return remainder < 2 ? 0 : 11 - remainder;
}
