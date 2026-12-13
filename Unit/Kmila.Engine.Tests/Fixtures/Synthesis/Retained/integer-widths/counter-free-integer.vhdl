-- Contraejemplo: contador con integer SIN rango (32 bits completos); la regla de estrechar el ancho por el rango declarado no debe aplicar porque no hay rango que acote.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity iw_free_integer is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    step  : in  std_logic_vector(7 downto 0);
    count : out std_logic_vector(31 downto 0)
  );
end entity iw_free_integer;

architecture rtl of iw_free_integer is
  signal c : integer := 0;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' or c > integer'high - 256 then
        c <= 0;
      else
        c <= c + to_integer(unsigned(step));
      end if;
    end if;
  end process;

  count <= std_logic_vector(to_signed(c, 32));
end architecture rtl;
