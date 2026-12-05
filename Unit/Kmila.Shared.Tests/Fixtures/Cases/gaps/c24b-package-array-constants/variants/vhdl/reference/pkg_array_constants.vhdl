-- Package constants of array types, indexed (C24b, from math_real's EPSILON table).
package epp2 is
  type real_arr_0_3 is array (natural range 0 to 3) of real;
  constant eps : real_arr_0_3 := (1.0, 0.5, 0.25, 0.125);
  type int_arr is array (0 to 2) of integer;
  constant tab : int_arr := (4, 5, 6);
end package;
use work.epp2.all;
entity pkg_array_constants is
end entity;
architecture sim of pkg_array_constants is
  signal a, c : real := 0.0;
  signal b, d : integer := 0;
begin
  a <= eps(1);
  b <= tab(2);
  process
    variable k : integer := 2;
  begin
    wait for 1 ns;
    c <= eps(k);
    d <= tab(k - 1);
    wait;
  end process;
end architecture;
