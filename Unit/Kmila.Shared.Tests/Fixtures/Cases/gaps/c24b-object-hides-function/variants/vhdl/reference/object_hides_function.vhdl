-- C24b: an object in scope hides a function of the same name (LRM 12.3). math_complex declares ARG;
-- the formal and the local `arg` below are sliced and indexed, also inside conversions and reductions,
-- with bounds that are constants of each call.
library ieee;
use ieee.std_logic_1164.all;
use ieee.math_complex.all;

entity object_hides_function is
end entity;

architecture sim of object_hides_function is
  function f (arg : std_logic_vector) return std_logic is
  begin
    if or (std_logic_vector (arg (2 downto 0))) = '0' then
      return '0';
    end if;
    return '1';
  end function;
  function g (x : std_logic_vector; check_error : boolean := true) return std_logic is
    constant w : integer := x'high;
    variable arg : std_logic_vector (w downto 0);
  begin
    arg := x;
    if (arg(0) = 'X') then
      return 'X';
    elsif check_error and
      (and (STD_ULOGIC_VECTOR (arg (w-1 downto 0)))
       = '1') then
      return '1';
    end if;
    return to_X01(arg (w - 1));
  end function;
  signal p : std_logic_vector(3 downto 0) := "1010";
  signal r : std_logic_vector(3 downto 0) := "1000";
  signal s : std_logic_vector(3 downto 0) := "1110";
  signal t : std_logic_vector(3 downto 0) := "0110";
  signal y1, y2, y3, y4 : std_logic;
begin
  y1 <= f(p);
  y2 <= f(r);
  y3 <= g(s);
  y4 <= g(t);
end architecture;
