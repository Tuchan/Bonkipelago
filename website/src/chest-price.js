export const DEFAULT_FORMULA = "min(50, round(2 * (pow(1.22, n) - 1) + 2 * n))";

export const MAX_PRICE = 999999999;

export function roundHalfUp(value) {
  if (!Number.isFinite(value)) throw new Error("Not a number");
  return Math.floor(value + 0.5);
}

export function clamp(value) {
  if (value < 0) return 0;
  if (value > MAX_PRICE) return MAX_PRICE;
  return value;
}

export function evaluate(formula, n, prev) {
  const parser = new Parser(formula, n, prev);
  const value = parser.expr();
  parser.skip();
  if (parser.i !== parser.s.length) throw new Error("Unexpected text");
  if (!Number.isFinite(value)) throw new Error("Not a number");
  return value;
}

export function preview(prices, formula, count = 12) {
  const text = String(formula || "").trim() || DEFAULT_FORMULA;
  const shown = [];
  let prev = 0;
  for (let n = 0; n < count; n++) {
    let price;
    if (n < prices.length) price = prices[n];
    else {
      try {
        price = clamp(roundHalfUp(evaluate(text, n, prev)));
      } catch (error) {
        return { prices: shown, error: error.message || "Bad formula" };
      }
    }
    shown.push(price);
    prev = price;
  }
  return { prices: shown, error: "" };
}

export function pricingHelp(slots, formula, count) {
  if (!count) return { prices: [], text: "Raise Checks per character to set prices for Archipelago chests." };
  const { prices, error } = preview(slots, formula, Math.min(3, count));
  if (error) {
    const detail = error.length > 40 ? error.slice(0, 40) + "..." : error;
    return { prices: [], text: `Check the formula for chest ${prices.length + 1}. ${detail}` };
  }
  const text = slots.length
    ? "Edit each price in silver. The formula fills new slots. Each character keeps their place across runs."
    : "n = chests opened by this character\nprev = last price (starts at 0)\nround, pow, min, max  •  true = 1, false = 0";
  return { prices, text };
}

class Parser {
  constructor(text, n, prev) {
    this.s = text;
    this.i = 0;
    this.n = n;
    this.prev = prev;
  }

  skip() {
    while (this.i < this.s.length && " \t\r\n".includes(this.s[this.i])) this.i++;
  }

  starts(text) {
    return this.s.startsWith(text, this.i);
  }

  expr() {
    return this.comparison();
  }

  comparison() {
    let value = this.sum();
    while (true) {
      this.skip();
      let op = null;
      for (const name of ["==", "!=", "<=", ">=", "<", ">"]) {
        if (this.starts(name)) {
          op = name;
          break;
        }
      }
      if (op == null) return value;
      this.i += op.length;
      const right = this.sum();
      let ok = false;
      if (op === "==") ok = value === right;
      else if (op === "!=") ok = value !== right;
      else if (op === "<=") ok = value <= right;
      else if (op === ">=") ok = value >= right;
      else if (op === "<") ok = value < right;
      else ok = value > right;
      value = ok ? 1 : 0;
    }
  }

  sum() {
    let value = this.product();
    while (true) {
      this.skip();
      if (this.i >= this.s.length || (this.s[this.i] !== "+" && this.s[this.i] !== "-")) return value;
      const op = this.s[this.i];
      this.i++;
      const right = this.product();
      value = op === "+" ? value + right : value - right;
    }
  }

  product() {
    let value = this.unary();
    while (true) {
      this.skip();
      if (this.i >= this.s.length || (this.s[this.i] !== "*" && this.s[this.i] !== "/")) return value;
      const op = this.s[this.i];
      this.i++;
      const right = this.unary();
      if (op === "*") value *= right;
      else {
        if (right === 0) throw new Error("Division by zero");
        value /= right;
      }
    }
  }

  unary() {
    this.skip();
    if (this.i < this.s.length && this.s[this.i] === "-") {
      this.i++;
      return -this.unary();
    }
    return this.primary();
  }

  primary() {
    this.skip();
    if (this.i >= this.s.length) throw new Error("Expected a value");
    const ch = this.s[this.i];
    if (isDigit(ch)) return this.number();
    if (isLetter(ch)) {
      const name = this.name();
      this.skip();
      if (this.i < this.s.length && this.s[this.i] === "(") return this.call(name);
      if (name === "n") return this.n;
      if (name === "prev") return this.prev;
      throw new Error(`Unknown name ${name}`);
    }
    if (ch === "(") {
      this.i++;
      const value = this.expr();
      this.skip();
      if (this.i >= this.s.length || this.s[this.i] !== ")") throw new Error("Expected )");
      this.i++;
      return value;
    }
    throw new Error("Expected a value");
  }

  call(name) {
    this.i++;
    const args = [];
    this.skip();
    if (this.i < this.s.length && this.s[this.i] === ")") this.i++;
    else {
      while (true) {
        args.push(this.expr());
        this.skip();
        if (this.i < this.s.length && this.s[this.i] === ",") {
          this.i++;
          continue;
        }
        if (this.i < this.s.length && this.s[this.i] === ")") {
          this.i++;
          break;
        }
        throw new Error("Expected )");
      }
    }
    if (name === "round") {
      if (args.length !== 1) throw new Error("round needs 1 value");
      return roundHalfUp(args[0]);
    }
    if (name === "min" || name === "max") {
      if (args.length !== 2) throw new Error(`${name} needs 2 values`);
      return name === "min" ? Math.min(args[0], args[1]) : Math.max(args[0], args[1]);
    }
    if (name === "pow") {
      if (args.length !== 2) throw new Error("pow needs 2 values");
      const value = Math.pow(args[0], args[1]);
      if (!Number.isFinite(value)) throw new Error("Not a number");
      return value;
    }
    throw new Error(`Unknown name ${name}`);
  }

  number() {
    const start = this.i;
    while (this.i < this.s.length && isDigit(this.s[this.i])) this.i++;
    if (this.i + 1 < this.s.length && this.s[this.i] === "." && isDigit(this.s[this.i + 1])) {
      this.i++;
      while (this.i < this.s.length && isDigit(this.s[this.i])) this.i++;
    }
    return Number(this.s.slice(start, this.i));
  }

  name() {
    const start = this.i;
    this.i++;
    while (this.i < this.s.length && isLetter(this.s[this.i])) this.i++;
    return this.s.slice(start, this.i);
  }
}

function isLetter(ch) {
  return (ch >= "a" && ch <= "z") || (ch >= "A" && ch <= "Z");
}

function isDigit(ch) {
  return ch >= "0" && ch <= "9";
}
