-- Copia de entrada y salida (LRM 4.2.2.1): los parámetros variables escalares se
-- pasan por copia; `p(v, v, w)` con `a : inout` y `b : in` lee en `b` el valor de
-- `v` al llamar, aunque `a` cambie antes.
library ieee;
use ieee.std_logic_1164.all;

entity copia is
  port (vo : out integer; wo : out integer; xo : out std_logic_vector(3 downto 0));
end entity;

architecture sim of copia is
  procedure p(variable a : inout integer; b : in integer; variable o : out integer) is
  begin
    a := a + 1;
    o := b;
  end procedure;

  procedure setbit(variable bit_o : out std_logic) is
  begin
    bit_o := '1';
  end procedure;
begin
  process
    variable v : integer := 5;
    variable w : integer := 0;
    variable x : std_logic_vector(3 downto 0) := "0000";
  begin
    wait for 1 ns;
    p(v, v, w);
    setbit(x(2));
    vo <= v;
    wo <= w;
    xo <= x;
    wait;
  end process;
end architecture;
