-- G109: asociación nombrada fuera de orden y parámetros con valor por omisión,
-- en procedimientos y funciones.
library ieee;
use ieee.std_logic_1164.all;

entity g109 is
  port (r1 : out integer; r2 : out integer; r3 : out integer; r4 : out integer);
end entity;

architecture sim of g109 is
  procedure diff(a : in integer; b : in integer; signal r : out integer) is
  begin
    r <= a - b;
  end procedure;

  procedure scaled(a : in integer; k : in integer := 3; signal r : out integer) is
  begin
    r <= a * k;
  end procedure;

  function pack(x : integer; y : integer := 4) return integer is
  begin
    return x * 10 + y;
  end function;
begin
  process
  begin
    wait for 1 ns;
    diff(b => 1, a => 10, r => r1);
    scaled(5, r => r2);
    r3 <= pack(y => 2, x => 7);
    r4 <= pack(6);
    wait;
  end process;
end architecture;
