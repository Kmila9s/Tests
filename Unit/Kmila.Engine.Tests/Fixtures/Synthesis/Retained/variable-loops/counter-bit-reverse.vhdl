-- Contraejemplo: un for sobre variable que solo invierte el orden de los bits (cableado puro); no hay acumulacion ni aritmetica, asi que no debe estimarse logica por el lazo.
library ieee;
use ieee.std_logic_1164.all;

entity vl_bit_reverse is
  port (
    clk  : in  std_logic;
    din  : in  std_logic_vector(15 downto 0);
    dout : out std_logic_vector(15 downto 0)
  );
end entity vl_bit_reverse;

architecture rtl of vl_bit_reverse is
begin
  process (clk)
    variable r : std_logic_vector(15 downto 0);
  begin
    if rising_edge(clk) then
      for i in 0 to 15 loop
        r(i) := din(15 - i);
      end loop;
      dout <= r;
    end if;
  end process;
end architecture rtl;
