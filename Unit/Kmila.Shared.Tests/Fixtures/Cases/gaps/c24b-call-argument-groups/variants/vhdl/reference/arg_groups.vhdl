-- A parenthesised group in the argument of a standard function (integer(real(n) * (g - 1.0)),
-- from math_real's LOG): its tokens were skipped and the argument lost an operand (C24b).
entity arg_groups is
end entity;
architecture sim of arg_groups is
  signal a, b, c : integer := 0;
begin
  process
    variable n : integer := 128;
    variable g : real := 1.25;
  begin
    wait for 1 ns;
    a <= integer(real(n) * (g - 1.0));
    b <= integer((g - 1.0) * real(n));
    c <= integer(g * (g + 1.0));
    wait;
  end process;
end architecture;
