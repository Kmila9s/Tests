-- Subprogram locals initialised with expressions of the parameters (C24b, from math_real's bodies).
entity local_initials is
end entity;
architecture sim of local_initials is
  function f1(y : real) return real is variable v : real := y; begin return v; end function;
  function f2(y : real) return real is variable v : real := abs(y); begin return v; end function;
  function f3(y : real) return real is variable v : real := 2.0; begin return v + y; end function;
  function f4(n : integer) return integer is variable v : integer := abs(n); begin return v; end function;
  function f5(y : real) return real is variable v : real := y * 2.0; begin return v; end function;
  function f6(y : real) return boolean is constant c : boolean := y < 0.0; begin return c; end function;
  signal a1, a2, a3, a5 : real := 0.0;
  signal a4 : integer := 0;
  signal a6 : boolean := false;
begin
  process
  begin
    wait for 1 ns;
    a1 <= f1(-1.5); a2 <= f2(-1.5); a3 <= f3(-1.5); a4 <= f4(-3); a5 <= f5(-1.5); a6 <= f6(-1.5);
    wait;
  end process;
end architecture;
