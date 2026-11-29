import math

DEFAULT_FORMULA = "min(50, round(2 * (pow(1.22, n) - 1) + 2 * n))"
MAX_PRICE = 999_999_999
MAX_PRICES = 100

class FormulaError(Exception):
    pass

def priceAt(prices, formula, paid):
    text = (formula or "").strip() or DEFAULT_FORMULA
    previous = 0
    price = 0
    for opening in range(paid + 1):
        if opening < len(prices):
            price = prices[opening]
        else:
            price = clamp(roundHalfUp(evaluate(text, opening, previous)))
        previous = price
    return price

def checkFormula(formula):
    text = (formula or "").strip()
    if not text:
        raise FormulaError("Formula is empty")
    if len(text) > 500:
        raise FormulaError("Formula is too long")
    previous = 0
    for opening in range(8):
        price = roundHalfUp(evaluate(text, opening, previous))
        if price < 0 or price > MAX_PRICE:
            raise FormulaError(f"Price at opening {opening + 1} is out of range")
        previous = price
    return text

def wholePrice(entry):
    if isinstance(entry, bool):
        raise FormulaError("Price must be a whole number")
    if isinstance(entry, int):
        value = entry
    elif isinstance(entry, float) and entry.is_integer():
        value = int(entry)
    else:
        text = str(entry).strip()
        if not text.isdigit():
            raise FormulaError("Price must be a whole number")
        value = int(text)
    if value < 0 or value > MAX_PRICE:
        raise FormulaError("Price must be from 0 to 999999999")
    return value

def evaluate(formula, opening, previous):
    parser = FormulaParser(formula, opening, previous)
    value = parser.readExpression()
    parser.skipSpace()
    if parser.index != len(parser.text):
        raise FormulaError("Unexpected text")
    if not math.isfinite(value):
        raise FormulaError("Not a number")
    return value

class FormulaParser:
    def __init__(self, text, opening, previous):
        self.text = text
        self.index = 0
        self.opening = opening
        self.previous = previous

    def skipSpace(self):
        while self.index < len(self.text) and self.text[self.index] in " \t\r\n":
            self.index += 1

    def startsWith(self, text):
        return self.text.startswith(text, self.index)

    def readExpression(self):
        return self.readComparison()

    def readComparison(self):
        value = self.readSum()
        while True:
            self.skipSpace()
            operator = None
            for name in ("==", "!=", "<=", ">=", "<", ">"):
                if self.startsWith(name):
                    operator = name
                    break
            if operator is None:
                return value
            self.index += len(operator)
            right = self.readSum()
            if operator == "==":
                matches = value == right
            elif operator == "!=":
                matches = value != right
            elif operator == "<=":
                matches = value <= right
            elif operator == ">=":
                matches = value >= right
            elif operator == "<":
                matches = value < right
            else:
                matches = value > right
            if matches:
                value = 1.0
            else:
                value = 0.0

    def readSum(self):
        value = self.readProduct()
        while True:
            self.skipSpace()
            if self.index >= len(self.text) or self.text[self.index] not in "+-":
                return value
            operator = self.text[self.index]
            self.index += 1
            right = self.readProduct()
            if operator == "+":
                value = value + right
            else:
                value = value - right

    def readProduct(self):
        value = self.readUnary()
        while True:
            self.skipSpace()
            if self.index >= len(self.text) or self.text[self.index] not in "*/":
                return value
            operator = self.text[self.index]
            self.index += 1
            right = self.readUnary()
            if operator == "*":
                value = value * right
            else:
                if right == 0:
                    raise FormulaError("Division by zero")
                value = value / right

    def readUnary(self):
        self.skipSpace()
        if self.index < len(self.text) and self.text[self.index] == "-":
            self.index += 1
            return -self.readUnary()
        return self.readPrimary()

    def readPrimary(self):
        self.skipSpace()
        if self.index >= len(self.text):
            raise FormulaError("Expected a value")
        character = self.text[self.index]
        if character.isascii() and character.isdigit():
            return self.readNumber()
        if character.isascii() and character.isalpha():
            name = self.readName()
            self.skipSpace()
            if self.index < len(self.text) and self.text[self.index] == "(":
                return self.readCall(name)
            if name == "n":
                return float(self.opening)
            if name == "prev":
                return float(self.previous)
            raise FormulaError(f"Unknown name {name}")
        if character == "(":
            self.index += 1
            value = self.readExpression()
            self.skipSpace()
            if self.index >= len(self.text) or self.text[self.index] != ")":
                raise FormulaError("Expected )")
            self.index += 1
            return value
        raise FormulaError("Expected a value")

    def readCall(self, name):
        self.index += 1
        arguments = []
        self.skipSpace()
        if self.index < len(self.text) and self.text[self.index] == ")":
            self.index += 1
        else:
            while True:
                arguments.append(self.readExpression())
                self.skipSpace()
                if self.index < len(self.text) and self.text[self.index] == ",":
                    self.index += 1
                    continue
                if self.index < len(self.text) and self.text[self.index] == ")":
                    self.index += 1
                    break
                raise FormulaError("Expected )")
        if name == "round":
            if len(arguments) != 1:
                raise FormulaError("round needs 1 value")
            return float(roundHalfUp(arguments[0]))
        if name == "min" or name == "max":
            if len(arguments) != 2:
                raise FormulaError(f"{name} needs 2 values")
            if name == "min":
                return min(arguments)
            return max(arguments)
        if name == "pow":
            if len(arguments) != 2:
                raise FormulaError("pow needs 2 values")
            value = math.pow(arguments[0], arguments[1])
            if not math.isfinite(value):
                raise FormulaError("Not a number")
            return value
        raise FormulaError(f"Unknown name {name}")

    def readNumber(self):
        start = self.index
        while self.index < len(self.text) and self.text[self.index].isascii() and self.text[self.index].isdigit():
            self.index += 1
        if (
            self.index + 1 < len(self.text)
            and self.text[self.index] == "."
            and self.text[self.index + 1].isascii()
            and self.text[self.index + 1].isdigit()
        ):
            self.index += 1
            while self.index < len(self.text) and self.text[self.index].isascii() and self.text[self.index].isdigit():
                self.index += 1
        return float(self.text[start:self.index])

    def readName(self):
        start = self.index
        self.index += 1
        while self.index < len(self.text) and self.text[self.index].isascii() and self.text[self.index].isalpha():
            self.index += 1
        return self.text[start:self.index]

def roundHalfUp(value):
    if not math.isfinite(value):
        raise FormulaError("Not a number")
    return math.floor(value + 0.5)

def clamp(value):
    if value < 0:
        return 0
    if value > MAX_PRICE:
        return MAX_PRICE
    return int(value)