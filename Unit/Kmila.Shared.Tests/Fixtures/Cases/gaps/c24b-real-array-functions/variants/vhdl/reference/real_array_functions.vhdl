-- Functions returning arrays of reals (C24b, from math_real's CORDIC).
entity real_array_functions is
end entity;
architecture sim of real_array_functions is
  type real_arr_3 is array (natural range 0 to 2) of real;
  function h(x0 : real) return real_arr_3 is
    variable v : real_arr_3;
  begin
    v(0) := x0;
    v(1) := 2.0;
    return v;
  end function;
  function h2(x0 : real) return real_arr_3 is
  begin
    return (x0, 0.0, 3.0);
  end function;
  signal a, b, c, d : real := 0.0;
begin
  process
    variable r : real_arr_3;
  begin
    wait for 1 ns;
    r := h(1.5);
    a <= r(0);
    b <= r(1);
    r := h2(1.5);
    c <= r(0) + r(2);
    d <= h(4.0)(0);
    wait;
  end process;
end architecture;
