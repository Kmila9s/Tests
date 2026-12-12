-- Ejerce: desplazamiento a la izquierda de 16 bits por cantidad variable de 4 bits, shift_left(x, to_integer(n)), con salida registrada.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vs_shl16 is
  port (
    clk  : in  std_logic;
    x    : in  unsigned(15 downto 0);
    n    : in  unsigned(3 downto 0);
    y    : out unsigned(15 downto 0)
  );
end entity vs_shl16;

architecture rtl of vs_shl16 is
begin
  process (clk)
  begin
    if rising_edge(clk) then
      y <= shift_left(x, to_integer(n));
    end if;
  end process;
end architecture rtl;
