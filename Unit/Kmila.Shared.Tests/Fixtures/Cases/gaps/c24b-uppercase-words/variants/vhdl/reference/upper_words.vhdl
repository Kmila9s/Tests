-- Upper-case VHDL (C24b, from the IEEE sources): TRUE/FALSE, ABS, keywords.
ENTITY upper_words IS
END ENTITY;
ARCHITECTURE sim OF upper_words IS
  FUNCTION f(Y : IN REAL) RETURN REAL IS
    CONSTANT NEG : BOOLEAN := Y < 0.0;
    VARIABLE YL : REAL := ABS(Y);
    VARIABLE R : BOOLEAN;
  BEGIN
    IF YL > 1.0 THEN
      YL := 1.0 / YL;
      R := TRUE;
    ELSE
      R := FALSE;
    END IF;
    IF NEG AND R THEN
      RETURN -YL;
    END IF;
    RETURN YL;
  END FUNCTION;
  SIGNAL a, b, c : REAL := 0.0;
  SIGNAL t : BOOLEAN := FALSE;
BEGIN
  PROCESS
  BEGIN
    WAIT FOR 1 NS;
    a <= f(-4.0);
    b <= f(0.5);
    c <= ABS(-2.5);
    t <= TRUE;
    WAIT;
  END PROCESS;
END ARCHITECTURE;
